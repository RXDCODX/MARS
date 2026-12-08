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
    private static readonly TimeSpan VoiceConnectTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan VoiceDisconnectTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan HubConnectTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan HubStateTimeout = TimeSpan.FromSeconds(5);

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
    private readonly Lock _connectGate = new();
    private CancellationTokenSource? _connectCancellation;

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
                await _monitorTask.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
            }
            catch (TimeoutException)
            {
                logger.LogWarning(
                    "Фоновая проверка Discord TTS routing не завершилась за 5 секунд"
                );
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
                await _playbackTask.WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None);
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

        var lockTaken = await _stateLock.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            SetRouting(false);
            StopCurrentPlayback();
            ClearQueue();
            await DisconnectHubAsync(CancellationToken.None);
            if (lockTaken)
            {
                DisconnectVoiceIfConnected("stop");
            }
        }
        finally
        {
            if (lockTaken)
            {
                _stateLock.Release();
            }
            else
            {
                logger.LogError(
                    "Состояние Discord TTS relay не освободилось за 5 секунд: выхожу из канала без блокировки"
                );
                DisconnectVoiceIfConnected("stop-timeout");
            }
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
            FinishPhrase(writer);
            await WaitForPlaybackFinishAsync(connection, pcmAudio.Length, cancellationToken);
        }
        catch
        {
            ResetVoiceConnection("playback-error");
            throw;
        }
    }

    /// <summary>
    /// Помечает фразу завершённой, оставляя аудиоканал соединения открытым.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Нужен именно <see cref="AudioWriter.SignalSilence"/>, а не
    /// <see cref="AudioWriter.SignalCompletion"/>: completion терминирует канал
    /// соединения навсегда. После этого <c>VoiceConnection.SendAudioAsync</c>
    /// крутится вхолостую — на каждой итерации создаёт <c>PeriodicTimer</c> и
    /// арендует буфер в <c>ArrayPool</c>, который уже не возвращается, — а
    /// <c>TryWrite</c> всех последующих writer'ов возвращает <c>false</c>,
    /// поэтому в канал не попадает ни одного кадра. В живом стенде это выглядело
    /// как «бот в канале, микрофон горит, звука нет» вместе с ростом RSS до
    /// десятков гигабайт и загрузкой всех ядер.
    /// </para>
    /// <para>
    /// Silence вместо этого дофлашивает хвост энкодера, ставит пять кадров
    /// тишины и переводит канал в <c>Paused</c>: следующая фраза играется в том
    /// же соединении.
    /// </para>
    /// </remarks>
    internal static void FinishPhrase(AudioWriter writer) => writer.SignalSilence();

    internal async Task LeaveVoiceChannelAsync(
        string reason,
        CancellationToken cancellationToken = default
    )
    {
        // Отменяем незавершённое подключение: иначе выход ждал бы его таймаут.
        CancelPendingConnect();

        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            if (!IsVoiceRoutingEnabled && _voiceConnection is null && !_ttsHubClient.IsConnected)
            {
                return;
            }

            SetRouting(false);
            StopCurrentPlayback();
            ClearQueue();
            await DisconnectHubAsync(cancellationToken);
            ResetVoiceConnection(reason);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private void CancelPendingConnect()
    {
        lock (_connectGate)
        {
            try
            {
                _connectCancellation?.Cancel();
            }
            catch (ObjectDisposedException) { }
        }
    }

    private async Task<VoiceConnection> ConnectVoiceAsync(
        DiscordChannel channel,
        CancellationToken cancellationToken
    )
    {
        var connectCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken
        );
        lock (_connectGate)
        {
            _connectCancellation = connectCancellation;
        }

        var connectTask = channel.ConnectAsync();
        try
        {
            return await connectTask.WaitAsync(VoiceConnectTimeout, connectCancellation.Token);
        }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "Голосовое подключение Discord не завершилось за {Seconds} секунд",
                VoiceConnectTimeout.TotalSeconds
            );
            DisposeAbandonedConnection(connectTask);
            throw;
        }
        finally
        {
            lock (_connectGate)
            {
                if (ReferenceEquals(_connectCancellation, connectCancellation))
                {
                    _connectCancellation = null;
                }
            }
            connectCancellation.Dispose();
        }
    }

    /// <summary>
    /// Если подключение брошено по таймауту или выходу, оно всё равно может
    /// завершиться позже. Такое соединение нужно закрыть, иначе бот останется
    /// в канале-сироте.
    /// </summary>
    private static void DisposeAbandonedConnection(Task<VoiceConnection> connectTask)
    {
        _ = connectTask.ContinueWith(
            completed =>
            {
                if (!completed.IsCompletedSuccessfully)
                {
                    return;
                }

                _ = Task.Run(async () =>
                {
                    try
                    {
                        await completed.Result.DisposeAsync();
                    }
                    catch { }
                });
            },
            TaskScheduler.Default
        );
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
                ResetVoiceConnection("target-absent");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (OperationCanceledException)
        {
            // Подключение отменено выходом из канала: это штатный сценарий.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка обновления состояния Discord TTS routing");
            SetRouting(false);
            StopCurrentPlayback();
            ClearQueue();
            await DisconnectHubAsync(cancellationToken);
            ResetVoiceConnection("error");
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
            hubStarted = await _ttsHubClient
                .ConnectAsync(cancellationToken)
                .WaitAsync(HubConnectTimeout, cancellationToken);
        }
        catch (TimeoutException)
        {
            logger.LogError(
                "Подключение Discord к хабу TTS не завершилось за {Seconds} секунд",
                HubConnectTimeout.TotalSeconds
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Ошибка подключения Discord к хабу TTS");
        }

        if (hubStarted)
        {
            ApplyHubState(
                await _ttsHubClient
                    .GetStateAsync(cancellationToken)
                    .WaitAsync(HubStateTimeout, cancellationToken)
            );
            LogActivity(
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
            ApplyHubState(await _ttsHubClient.GetStateAsync().WaitAsync(HubStateTimeout));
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
            await _ttsHubClient
                .DisconnectAsync(cancellationToken)
                .WaitAsync(HubStateTimeout, cancellationToken);
        }
        catch (TimeoutException)
        {
            logger.LogWarning(
                "Отключение Discord от хаба TTS не завершилось за {Seconds} секунд",
                HubStateTimeout.TotalSeconds
            );
            return;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Ошибка отключения Discord от хаба TTS");
            return;
        }

        if (wasConnected)
        {
            LogActivity(
                "hub-disconnected",
                BusinessActivityOutcome.Succeeded,
                "отключился от хаба TTS"
            );
        }
    }

    private void LogActivity(
        string action,
        BusinessActivityOutcome outcome,
        string summary,
        string? reason = null
    ) =>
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
                Metadata = reason is null
                    ? null
                    : new Dictionary<string, string?> { ["reason"] = reason },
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
                        result = await ConnectVoiceAsync(channel, cancellationToken);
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

                        // op 4 мог уже перевести бота в канал, даже если
                        // Voice не дождался Ready. Без этого бот остался бы
                        // в канале без управляющего соединения.
                        ResetVoiceAfterFailedConnect();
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

    internal bool IsTargetUserInTargetChannel()
    {
        var userId = _configuration.TtsRelayTargetUserId;
        var channelId = _configuration.TtsRelayTargetVoiceChannelId;

        // Источник истины — голосовое состояние из gateway-кэша, а не список
        // участников канала: он мог не обновиться к моменту проверки.
        return userId != 0
            && channelId != 0
            && gatewayService.GetUserVoiceChannelId(userId) == channelId;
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
            if (args.ChannelId == _configuration.TtsRelayTargetVoiceChannelId)
            {
                await RefreshRoutingStateAsync();
            }
            else
            {
                // Выход не ждёт реконсиляции: иначе он стоял бы в очереди за
                // подключением, которое в этот момент может ещё идти.
                await LeaveVoiceChannelAsync("target-left", CancellationToken.None);
            }
            return;
        }

        if (
            client.CurrentUser is not null
            && args.UserId == client.CurrentUser.Id
            && args.ChannelId is null
            && (_voiceConnection is not null || IsVoiceRoutingEnabled)
        )
        {
            // Бота выкинули из канала или он отключился на стороне Discord.
            await LeaveVoiceChannelAsync("bot-left", CancellationToken.None);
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
            ResetVoiceConnection("playback-failed-voice");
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

    private void ResetVoiceConnection(string reason)
    {
        var connection = Interlocked.Exchange(ref _voiceConnection, null);
        if (connection is null)
        {
            return;
        }

        SendGatewayLeave();
        _ = DisposeVoiceConnectionAsync(connection, reason);
    }

    /// <summary>
    /// Подключение не удалось, но бот мог уже оказаться в канале после op 4.
    /// В этом состоянии управляющего voice-соединения нет, поэтому выходим
    /// только через gateway.
    /// </summary>
    private void ResetVoiceAfterFailedConnect()
    {
        logger.LogWarning(
            "Выхожу из голосового канала {ChannelId}: подключение не завершилось",
            _configuration.TtsRelayTargetVoiceChannelId
        );
        SendGatewayLeave();
    }

    private void SendGatewayLeave()
    {
        var guildId = gatewayService.GetGuildIdWithChannel(
            _configuration.TtsRelayTargetVoiceChannelId
        );
        if (guildId is not null)
        {
            _ = LeaveGuildVoiceAsync(guildId.Value);
        }
    }

    /// <summary>
    /// Просит Discord убрать бота из канала через gateway. Это не зависит от
    /// Voice и срабатывает, даже если закрытие voice-websocket зависло.
    /// </summary>
    private async Task LeaveGuildVoiceAsync(ulong guildId)
    {
        try
        {
            await gatewayService.SendVoiceLeaveAsync(guildId, CancellationToken.None);
            logger.LogInformation(
                "Discord получил запрос на выход бота из голосового канала {ChannelId}",
                _configuration.TtsRelayTargetVoiceChannelId
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Не удалось попросить Discord отключить бота от голосового канала {ChannelId}",
                _configuration.TtsRelayTargetVoiceChannelId
            );
        }
    }

    /// <summary>
    /// Новый Voice закрывает соединение асинхронно, но сеть может затянуть
    /// закрытие. Ограничиваем ожидание и страхуемся выходом через gateway.
    /// </summary>
    private async Task DisposeVoiceConnectionAsync(VoiceConnection connection, string reason)
    {
        try
        {
            await connection.DisconnectAsync().WaitAsync(VoiceDisconnectTimeout);
            await connection.DisposeAsync().AsTask().WaitAsync(VoiceDisconnectTimeout);
            LogActivity(
                "voice-disconnected",
                BusinessActivityOutcome.Succeeded,
                "отключился от голосового канала",
                reason
            );
        }
        catch (TimeoutException)
        {
            SendGatewayLeave();
            logger.LogError(
                "Voice не закрыл соединение за {Seconds} секунд ({Reason}); выход продублирован через gateway",
                VoiceDisconnectTimeout.TotalSeconds,
                reason
            );
            LogActivity(
                "voice-disconnect-timeout",
                BusinessActivityOutcome.Failed,
                "voice-соединение не закрылось вовремя",
                reason
            );
        }
        catch (Exception ex)
        {
            SendGatewayLeave();
            logger.LogWarning(ex, "Ошибка отключения от Discord voice канала ({Reason})", reason);
        }
    }

    private void DisconnectVoiceIfConnected(string reason) => ResetVoiceConnection(reason);

    private sealed record PcmChunk(byte[] Pcm, string Text);
}
