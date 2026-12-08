using System.Threading.Channels;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.Voice;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Shared.Contracts.TTS;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Options;
using DiscordConfiguration = MARS.Discord.Application.Configuration.DiscordConfiguration;

namespace MARS.Discord.Infrastructure.Services.TtsVoiceRelay;

/// <summary>
/// Пересылает озвученный TTS звук в голосовой канал Discord.
/// </summary>
/// <remarks>
/// Бот заходит в канал и говорит только пока в нём находится заданный
/// пользователь: иначе он наполнял бы гилдию речью в пустоту. Готовый PCM
/// приходит из хаба TTS, ставится в очередь и проигрывается последовательно,
/// чтобы фразы не перекрывали друг друга.
/// </remarks>
public class DiscordTtsVoiceRelayService(
    IDiscordGatewayService gatewayService,
    ITtsHubClient ttsHubClient,
    IOptions<DiscordConfiguration> configuration,
    IBusinessActivityLogger activityLogger,
    ILogger<DiscordTtsVoiceRelayService> logger
) : IDiscordTtsVoiceRelayService, IHostedService
{
    /// <summary>Частота, которую ожидает VoiceNext.</summary>
    public const int PcmSampleRate = 48000;

    /// <summary>Число каналов, которое ожидает VoiceNext.</summary>
    public const int PcmChannels = 2;

    /// <summary>
    /// Аварийный потолок очереди. Обычно очередь не ограничена, но синтез идёт
    /// быстрее реального времени, и зависшее воспроизведение не должно съесть
    /// всю память процесса.
    /// </summary>
    public const long MaxQueuedBytes = 1024L * 1024 * 1024;

    private static readonly TimeSpan RoutingRefreshInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PlaybackStartTimeout = TimeSpan.FromSeconds(2);

    private readonly DiscordConfiguration _configuration = configuration.Value;
    private readonly ITtsHubClient _ttsHubClient = ttsHubClient;
    private readonly SemaphoreSlim _stateLock = new(1, 1);
    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    private readonly Lock _queueLock = new();
    private readonly Channel<PcmChunk> _queue = Channel.CreateUnbounded<PcmChunk>(
        new UnboundedChannelOptions { SingleReader = false, SingleWriter = false }
    );
    private readonly CancellationTokenSource _lifetime = new();

    private VoiceConnection? _voiceConnection;
    private CancellationTokenSource? _monitorCancellation;
    private Task? _monitorTask;
    private Task? _playbackTask;
    private CancellationTokenSource? _playbackCancellation;
    private Task _currentPlaybackTask = Task.CompletedTask;
    private long _queuedBytes;
    private volatile bool _isVoiceRoutingEnabled;
    private volatile bool _isHubMuted;

    public bool IsVoiceRoutingEnabled => _isVoiceRoutingEnabled;

    internal VoiceConnection? VoiceConnection => _voiceConnection;

    internal Task CurrentPlaybackTask => _currentPlaybackTask;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (
            _configuration.TtsRelayTargetUserId == 0
            || _configuration.TtsRelayTargetVoiceChannelId == 0
        )
        {
            logger.LogWarning(
                "Discord TTS relay не настроен: задайте TtsRelayTargetUserId и TtsRelayTargetVoiceChannelId"
            );
        }

        gatewayService.RegisterVoiceStateUpdatedHandler(HandleVoiceStateUpdatedAsync);
        _ttsHubClient.AudioReceived += HandleHubAudio;
        _ttsHubClient.Stopped += HandleHubStopped;
        _ttsHubClient.StateChanged += HandleHubStateChanged;
        _ttsHubClient.Reconnected += HandleHubReconnected;
        _playbackTask = PlaybackLoopAsync(_lifetime.Token);
        _monitorCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            _lifetime.Token,
            cancellationToken
        );
        _monitorTask = MonitorRoutingStateAsync(_monitorCancellation.Token);

        await RefreshRoutingStateAsync(cancellationToken);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _lifetime.CancelAsync();
        _queue.Writer.TryComplete();

        if (_monitorTask is not null)
        {
            try
            {
                await _monitorTask;
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Ошибка остановки фоновой проверки Discord TTS routing");
            }
        }

        if (_playbackTask is not null)
        {
            try
            {
                await _playbackTask.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            }
            catch (OperationCanceledException) { }
            catch (TimeoutException)
            {
                logger.LogWarning(
                    "Очередь воспроизведения Discord TTS не завершилась за 10 секунд"
                );
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Ошибка остановки воспроизведения Discord TTS");
            }
        }

        _ttsHubClient.AudioReceived -= HandleHubAudio;
        _ttsHubClient.Stopped -= HandleHubStopped;
        _ttsHubClient.StateChanged -= HandleHubStateChanged;
        _ttsHubClient.Reconnected -= HandleHubReconnected;

        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            SetRouting(false);
            StopCurrentPlayback();
            ClearQueue();
            await DisconnectHubAsync(cancellationToken);
            DisconnectVoiceIfConnected();
        }
        finally
        {
            _stateLock.Release();
        }
    }

    public Task HandleRelayedAudioAsync(
        byte[] pcmAudio,
        int sampleRate,
        int channels,
        string text,
        CancellationToken cancellationToken = default
    )
    {
        if (pcmAudio is null || pcmAudio.Length == 0)
        {
            return Task.CompletedTask;
        }

        if (sampleRate != PcmSampleRate || channels != PcmChannels)
        {
            throw new ArgumentException(
                $"Ожидается PCM {PcmSampleRate} Hz stereo, получено {sampleRate} Hz / {channels} канал(ов)."
            );
        }

        if (!IsVoiceRoutingEnabled || _isHubMuted)
        {
            logger.LogDebug("Discord TTS relay: аудио отброшено, маршрутизация выключена");
            return Task.CompletedTask;
        }

        Enqueue(new PcmChunk(pcmAudio, text));

        return Task.CompletedTask;
    }

    internal virtual async Task PlayRelayedAudioCoreAsync(
        byte[] pcmAudio,
        int sampleRate,
        int channels,
        string text,
        CancellationToken cancellationToken = default
    )
    {
        if (pcmAudio.Length == 0)
        {
            return;
        }

        if (sampleRate != PcmSampleRate || channels != PcmChannels)
        {
            throw new ArgumentException(
                $"Ожидается PCM {PcmSampleRate} Hz stereo, получено {sampleRate} Hz / {channels} канал(ов)."
            );
        }

        var connection = await EnsureVoiceConnectionAsync(cancellationToken);
        if (connection is null)
        {
            throw new InvalidOperationException("Нет подключения к голосовому каналу Discord.");
        }

        try
        {
            var writer = connection.CreateAudioWriter(AudioFormat.S16LE48KHzStereoPCM);
            await writer.WriteAsync(pcmAudio, cancellationToken);
            writer.SignalCompletion();
            await WaitForPlaybackFinishAsync(connection, pcmAudio.Length, cancellationToken);
        }
        catch
        {
            ResetVoiceConnection();
            throw;
        }
    }

    internal async Task RefreshRoutingStateAsync(CancellationToken cancellationToken = default)
    {
        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            if (IsTargetUserInTargetChannel())
            {
                await EnableRoutingAsync(cancellationToken);
            }
            else
            {
                SetRouting(false);
                StopCurrentPlayback();
                ClearQueue();
                await DisconnectHubAsync(cancellationToken);
                DisconnectVoiceIfConnected();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка обновления состояния Discord TTS routing");
            SetRouting(false);
            StopCurrentPlayback();
            ClearQueue();
            await DisconnectHubAsync(cancellationToken);
            DisconnectVoiceIfConnected();
        }
        finally
        {
            _stateLock.Release();
        }
    }

    /// <summary>
    /// Включает релей: сначала голосовое подключение, затем соединение с хабом.
    /// Пока хаб не готов, TTS не должен считать Discord слушателем — иначе
    /// фразы синтезировались бы в никуда.
    /// </summary>
    private async Task EnableRoutingAsync(CancellationToken cancellationToken)
    {
        var connection = await EnsureVoiceConnectionAsync(cancellationToken);
        if (connection is null)
        {
            SetRouting(false);
            StopCurrentPlayback();
            ClearQueue();
            return;
        }

        var hubStarted = false;
        try
        {
            hubStarted = await _ttsHubClient.ConnectAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Ошибка подключения Discord к хабу TTS");
        }

        if (hubStarted)
        {
            ApplyHubState(await _ttsHubClient.GetStateAsync(cancellationToken));
            LogHubActivity(
                "hub-connected",
                BusinessActivityOutcome.Succeeded,
                "подключился к хабу TTS"
            );
        }

        SetRouting(_ttsHubClient.IsConnected);
        if (!IsVoiceRoutingEnabled)
        {
            StopCurrentPlayback();
            ClearQueue();
        }
    }

    private void ApplyHubState(MARS.Shared.Contracts.TTS.TtsPlaybackState? state)
    {
        if (state is null)
        {
            return;
        }

        _isHubMuted = state.IsStopped;
        if (_isHubMuted)
        {
            StopCurrentPlayback();
            ClearQueue();
        }
    }

    private void HandleHubAudio(byte[] pcm, string text)
    {
        _ = PushHubAudioAsync(pcm, text);
    }

    private async Task PushHubAudioAsync(byte[] pcm, string text)
    {
        try
        {
            await HandleRelayedAudioAsync(pcm, PcmSampleRate, PcmChannels, text);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ошибка приёма аудио из хаба TTS");
        }
    }

    private void HandleHubStopped()
    {
        _isHubMuted = true;
        StopCurrentPlayback();
        ClearQueue();
    }

    private void HandleHubStateChanged(bool isStopped)
    {
        _isHubMuted = isStopped;
        if (isStopped)
        {
            StopCurrentPlayback();
            ClearQueue();
        }
    }

    private void HandleHubReconnected() => _ = RefreshHubStateAsync();

    private async Task RefreshHubStateAsync()
    {
        try
        {
            ApplyHubState(await _ttsHubClient.GetStateAsync());
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось обновить состояние плеера TTS после реконнекта");
        }
    }

    private async Task DisconnectHubAsync(CancellationToken cancellationToken)
    {
        var wasConnected = _ttsHubClient.IsConnected;
        try
        {
            await _ttsHubClient.DisconnectAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Ошибка отключения Discord от хаба TTS");
            return;
        }

        if (wasConnected)
        {
            LogHubActivity(
                "hub-disconnected",
                BusinessActivityOutcome.Succeeded,
                "отключился от хаба TTS"
            );
        }
    }

    private void LogHubActivity(string action, BusinessActivityOutcome outcome, string summary) =>
        activityLogger.Log(
            new BusinessActivity
            {
                Category = "discord-tts-relay",
                Action = action,
                Outcome = outcome,
                ActorType = "service",
                ActorDisplayName = "MARS.Discord",
                Platform = "Discord",
                SubjectType = "voice-channel",
                SubjectId = _configuration.TtsRelayTargetVoiceChannelId.ToString(),
                Summary = summary,
            }
        );

    internal async Task<VoiceConnection?> EnsureVoiceConnectionAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = _voiceConnection;
        if (result is not null)
        {
            return result;
        }

        await _connectionLock.WaitAsync(cancellationToken);
        try
        {
            result = _voiceConnection;
            if (result is null)
            {
                var client = gatewayService.Client;
                var channel = client is null ? null : FindTargetVoiceChannel(client);

                if (channel is not null)
                {
                    try
                    {
                        result = await channel.ConnectAsync();
                        _voiceConnection = result;
                        logger.LogInformation(
                            "Discord бот подключился к voice каналу {ChannelId}",
                            _configuration.TtsRelayTargetVoiceChannelId
                        );
                        activityLogger.Log(
                            new BusinessActivity
                            {
                                Category = "discord-tts-relay",
                                Action = "voice-connected",
                                Outcome = BusinessActivityOutcome.Succeeded,
                                ActorType = "service",
                                ActorDisplayName = "MARS.Discord",
                                Platform = "Discord",
                                SubjectType = "voice-channel",
                                SubjectId = _configuration.TtsRelayTargetVoiceChannelId.ToString(),
                                Summary = "бот подключился к голосовому каналу",
                            }
                        );
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(
                            ex,
                            "Ошибка подключения к голосовому каналу Discord {ChannelId}",
                            _configuration.TtsRelayTargetVoiceChannelId
                        );
                        activityLogger.Log(
                            new BusinessActivity
                            {
                                Category = "discord-tts-relay",
                                Action = "voice-connected",
                                Outcome = BusinessActivityOutcome.Failed,
                                ActorType = "service",
                                ActorDisplayName = "MARS.Discord",
                                Platform = "Discord",
                                SubjectType = "voice-channel",
                                SubjectId = _configuration.TtsRelayTargetVoiceChannelId.ToString(),
                                Summary = "не удалось подключиться к голосовому каналу",
                            },
                            ex
                        );
                    }
                }
            }
        }
        finally
        {
            _connectionLock.Release();
        }

        return result;
    }

    internal DiscordChannel? FindTargetVoiceChannel(DiscordClient client)
    {
        DiscordChannel? result = null;

        if (_configuration.TtsRelayTargetVoiceChannelId != 0)
        {
            foreach (var guild in client.Guilds.Values)
            {
                if (
                    guild.Channels.TryGetValue(
                        _configuration.TtsRelayTargetVoiceChannelId,
                        out var channel
                    )
                )
                {
                    result = channel;
                    break;
                }
            }
        }

        return result;
    }

    private bool IsTargetUserInTargetChannel()
    {
        var client = gatewayService.Client;
        if (client is null || _configuration.TtsRelayTargetUserId == 0)
        {
            return false;
        }

        var channel = FindTargetVoiceChannel(client);

        return channel is not null
            && channel.Users.Any(user => user.Id == _configuration.TtsRelayTargetUserId);
    }

    private async Task MonitorRoutingStateAsync(CancellationToken cancellationToken)
    {
        using var periodicTimer = new PeriodicTimer(RoutingRefreshInterval);

        while (await periodicTimer.WaitForNextTickAsync(cancellationToken))
        {
            await RefreshRoutingStateAsync(cancellationToken);
        }
    }

    private async Task HandleVoiceStateUpdatedAsync(
        DiscordClient client,
        VoiceStateUpdatedEventArgs args
    )
    {
        if (
            _configuration.TtsRelayTargetUserId != 0
            && args.UserId == _configuration.TtsRelayTargetUserId
        )
        {
            await RefreshRoutingStateAsync();
        }
    }

    private async Task PlaybackLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var chunk in _queue.Reader.ReadAllAsync(cancellationToken))
            {
                using var playbackCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken
                );
                _playbackCancellation = playbackCancellation;
                _currentPlaybackTask = PlayChunkAsync(chunk, playbackCancellation.Token);

                try
                {
                    await _currentPlaybackTask;
                }
                finally
                {
                    _playbackCancellation = null;
                    CompleteChunk(chunk);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            logger.LogError(ex, "Очередь воспроизведения Discord TTS остановилась с ошибкой");
        }
    }

    private async Task PlayChunkAsync(PcmChunk chunk, CancellationToken cancellationToken)
    {
        try
        {
            if (!IsVoiceRoutingEnabled)
            {
                return;
            }

            await PlayRelayedAudioCoreAsync(
                chunk.Pcm,
                PcmSampleRate,
                PcmChannels,
                chunk.Text,
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка воспроизведения TTS в Discord voice");
            activityLogger.Log(
                new BusinessActivity
                {
                    Category = "discord-tts-relay",
                    Action = "playback-failed",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "service",
                    ActorDisplayName = "MARS.Discord",
                    Platform = "Discord",
                    SubjectType = "voice-channel",
                    SubjectId = _configuration.TtsRelayTargetVoiceChannelId.ToString(),
                    Summary = "не удалось воспроизвести фразу TTS в голосовом канале",
                },
                ex
            );
            ResetVoiceConnection();
        }
    }

    /// <summary>
    /// Новый Voice сам объявляет speaking при отправке первого кадра и
    /// заканчивает после пяти кадров тишины. Ждём реального завершения,
    /// ограничивая ожидание длительностью фразы.
    /// </summary>
    private static async Task WaitForPlaybackFinishAsync(
        VoiceConnection connection,
        int pcmBytes,
        CancellationToken cancellationToken
    )
    {
        var duration = TimeSpan.FromMilliseconds(
            pcmBytes / (double)(PcmSampleRate * PcmChannels * 2) * 1000
        );

        // Короткая фраза может завершиться раньше, чем мы заметим speaking.
        var startDeadline = DateTime.UtcNow + TimeSpan.FromSeconds(1);
        while (!connection.IsSpeaking && DateTime.UtcNow < startDeadline)
        {
            await Task.Delay(10, cancellationToken);
        }

        var deadline = DateTime.UtcNow + duration + TimeSpan.FromSeconds(2);
        while (connection.IsSpeaking && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10, cancellationToken);
        }
    }

    private void Enqueue(PcmChunk chunk)
    {
        lock (_queueLock)
        {
            if (chunk.Pcm.Length > MaxQueuedBytes)
            {
                logger.LogWarning(
                    "Discord TTS relay: фрагмент {Bytes} байт больше предела очереди {Limit}, отброшен",
                    chunk.Pcm.Length,
                    MaxQueuedBytes
                );
                return;
            }

            while (
                _queuedBytes + chunk.Pcm.Length > MaxQueuedBytes
                && _queue.Reader.TryRead(out var dropped)
            )
            {
                _queuedBytes -= dropped.Pcm.Length;
                logger.LogWarning(
                    "Discord TTS relay: очередь достигла {Limit} байт, старейший фрагмент отброшен",
                    MaxQueuedBytes
                );
            }

            if (!_queue.Writer.TryWrite(chunk))
            {
                logger.LogWarning("Discord TTS relay: очередь закрыта, фрагмент отброшен");
                return;
            }

            _queuedBytes += chunk.Pcm.Length;
        }
    }

    private void CompleteChunk(PcmChunk chunk)
    {
        lock (_queueLock)
        {
            _queuedBytes = Math.Max(0, _queuedBytes - chunk.Pcm.Length);
        }
    }

    private void ClearQueue()
    {
        lock (_queueLock)
        {
            while (_queue.Reader.TryRead(out var dropped))
            {
                _queuedBytes = Math.Max(0, _queuedBytes - dropped.Pcm.Length);
            }
        }
    }

    private void StopCurrentPlayback()
    {
        try
        {
            _playbackCancellation?.Cancel();
        }
        catch (ObjectDisposedException) { }
    }

    internal void SetRouting(bool enabled)
    {
        if (_isVoiceRoutingEnabled == enabled)
        {
            return;
        }

        _isVoiceRoutingEnabled = enabled;

        activityLogger.Log(
            new BusinessActivity
            {
                Category = "discord-tts-relay",
                Action = enabled ? "relay-enabled" : "relay-disabled",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "service",
                ActorDisplayName = "MARS.Discord",
                Platform = "Discord",
                SubjectType = "voice-channel",
                SubjectId = _configuration.TtsRelayTargetVoiceChannelId.ToString(),
                Summary = enabled
                    ? "включил релей TTS в голосовой канал"
                    : "выключил релей TTS в голосовом канале",
            }
        );
    }

    private void ResetVoiceConnection()
    {
        var connection = Interlocked.Exchange(ref _voiceConnection, null);
        if (connection is null)
        {
            return;
        }

        _ = DisposeVoiceConnectionAsync(connection);
    }

    /// <summary>
    /// Новый Voice закрывает соединение асинхронно, но сетевое закрытие всё
    /// равно может затянуться. Не ждём его в реконсиляции.
    /// </summary>
    private async Task DisposeVoiceConnectionAsync(VoiceConnection connection)
    {
        try
        {
            await connection.DisconnectAsync().WaitAsync(TimeSpan.FromSeconds(5));
            await connection.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ошибка отключения от Discord voice канала");
        }
    }

    private void DisconnectVoiceIfConnected() => ResetVoiceConnection();

    private sealed record PcmChunk(byte[] Pcm, string Text);
}
