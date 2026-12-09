using System.Globalization;
using System.Threading.Channels;
using DSharpPlus;
using DSharpPlus.EventArgs;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.Lavalink;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Contracts.TTS;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Options;
using DiscordConfiguration = MARS.Discord.Application.Configuration.DiscordConfiguration;

namespace MARS.Discord.Infrastructure.Services.TtsVoiceRelay;

/// <summary>
/// Пересылает озвученный TTS звук в голосовой канал Discord через Lavalink.
/// </summary>
/// <remarks>
/// <para>
/// Бот заходит в канал и говорит только пока в нём находится заданный
/// пользователь: иначе он наполнял бы гильдию речью в пустоту. Медиа отправляет
/// внешний узел Lavalink, поэтому бот лишь передаёт ему voice-сессию Discord и
/// команды воспроизведения. Сервис сам в канал не пишет.
/// </para>
/// <para>
/// Готовая фраза приходит из хаба TTS как WAV. Она кладётся в
/// <see cref="ITtsAudioBuffer"/>, а узлу передаётся ссылка
/// <c>/tts/audio/{id}</c>. Фразы играются последовательно, чтобы не
/// перекрывать друг друга.
/// </para>
/// </remarks>
public class DiscordTtsVoiceRelayService(
    IDiscordGatewayService gatewayService,
    ITtsHubClient ttsHubClient,
    ILavalinkNodeClient lavalink,
    ITtsAudioBuffer audioBuffer,
    IOptions<DiscordConfiguration> configuration,
    IOptions<ServiceEndpoints> endpoints,
    IBusinessActivityLogger activityLogger,
    ILogger<DiscordTtsVoiceRelayService> logger
) : IDiscordTtsVoiceRelayService, IHostedService
{
    /// <summary>
    /// Запас после расчётной длительности фразы: Lavalink успевает доиграть
    /// хвост, прежде чем начнётся следующая.
    /// </summary>
    private const int PlaybackTailMilliseconds = 300;

    /// <summary>Причина teardown: целевой пользователь ушёл из канала.</summary>
    private const string TargetLeftTeardownReason = "target-left";

    /// <summary>Причина teardown: бота вывели из канала на стороне Discord.</summary>
    private const string BotLeftTeardownReason = "bot-left";

    private static readonly TimeSpan RoutingRefreshInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan HubConnectTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan HubStateTimeout = TimeSpan.FromSeconds(5);

    private readonly DiscordConfiguration _configuration = configuration.Value;
    private readonly ServiceEndpoints _endpoints = endpoints.Value;
    private readonly ITtsHubClient _ttsHubClient = ttsHubClient;
    private readonly ILavalinkNodeClient _lavalink = lavalink;
    private readonly ITtsAudioBuffer _audioBuffer = audioBuffer;
    private readonly SemaphoreSlim _stateLock = new(1, 1);
    private readonly Lock _queueLock = new();
    private readonly Lock _playbackCancellationLock = new();
    private readonly Lock _enableCancellationLock = new();
    private readonly Lock _backgroundWorkLock = new();
    private readonly Channel<PlaybackItem> _queue = Channel.CreateUnbounded<PlaybackItem>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false }
    );
    private readonly CancellationTokenSource _lifetime = new();

    private CancellationTokenSource? _monitorCancellation;
    private Task? _monitorTask;
    private Task? _playbackTask;
    private CancellationTokenSource? _playbackCancellation;
    private CancellationTokenSource? _enableCancellation;
    private Task _backgroundWork = Task.CompletedTask;

    /// <summary>
    /// Гильдия, в которой бот входит или уже вошёл в голосовой канал.
    /// Выставляется до входа, чтобы отмена посередине (например, уход
    /// пользователя) всё равно знала, откуда выводить бота.
    /// </summary>
    private ulong? _voiceGuildId;

    private volatile bool _isVoiceRoutingEnabled;
    private volatile bool _isHubMuted;

    public bool IsVoiceRoutingEnabled => _isVoiceRoutingEnabled;

    public Task StartAsync(CancellationToken cancellationToken)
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

        // Первичная реконсиляция идёт в фоне: она может занять до ~40 секунд
        // (узел, вход в канал, хаб), а готовность хоста не должна её ждать.
        // Монитор всё равно повторит попытку, если эта сорвётся.
        QueueBackgroundWork(RefreshRoutingStateAsync);

        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        // Отменяем незавершённый вход до захвата блокировки: иначе остановка
        // стояла бы за ConnectAsync узла и 20-секундным ожиданием сессии.
        CancelPendingEnable();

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
            await TeardownAsync("stop", CancellationToken.None);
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
                    "Состояние Discord TTS relay не освободилось за 5 секунд: завершаю без блокировки"
                );
            }
        }
    }

    internal virtual string? ResolveBotUserId() =>
        gatewayService.Client?.CurrentUser?.Id.ToString(CultureInfo.InvariantCulture);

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

    internal async Task RefreshRoutingStateAsync(CancellationToken cancellationToken = default)
    {
        await _stateLock.WaitAsync(cancellationToken);
        CancellationTokenSource? enableCancellation = null;
        try
        {
            // Проверка идёт уже под блокировкой: пока ждали, пользователь мог
            // уйти или вернуться, поэтому решение принимается по свежему
            // голосовому состоянию, а не по тому, что было до ожидания.
            if (!IsTargetUserInTargetChannel())
            {
                if (IsVoiceRoutingEnabled || _voiceGuildId is not null || _ttsHubClient.IsConnected)
                {
                    await TeardownAsync("target-absent", CancellationToken.None);
                }

                return;
            }

            enableCancellation = BeginEnable(cancellationToken);
            await EnableRoutingAsync(enableCancellation.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (OperationCanceledException)
        {
            // Вход отменён выходом из канала или остановкой: это штатный
            // сценарий, а частично поднятое состояние снимет следующий teardown.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка обновления состояния Discord TTS routing");
            await TeardownAsync("error", CancellationToken.None);
        }
        finally
        {
            if (enableCancellation is not null)
            {
                EndEnable(enableCancellation);
            }

            _stateLock.Release();
        }
    }

    internal async Task LeaveVoiceChannelAsync(
        string reason,
        CancellationToken cancellationToken = default
    )
    {
        // Отменяем незавершённый вход до ожидания блокировки: иначе выход
        // стоял бы за ConnectAsync узла и 20-секундным ожиданием сессии, а бот
        // успел бы войти уже после ухода пользователя.
        CancelPendingEnable();

        await _stateLock.WaitAsync(cancellationToken);
        try
        {
            // Пока ждали блокировку, пользователь мог вернуться в канал:
            // тогда выход уже не нужен и сорвал бы только что поднятую сессию.
            if (
                string.Equals(reason, TargetLeftTeardownReason, StringComparison.Ordinal)
                && IsTargetUserInTargetChannel()
            )
            {
                return;
            }

            await TeardownAsync(reason, CancellationToken.None);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    /// <summary>
    /// Регистрирует CTS незавершённого входа, чтобы <see cref="LeaveVoiceChannelAsync"/>
    /// и <see cref="StopAsync"/> могли отменить его до захвата <see cref="_stateLock"/>.
    /// </summary>
    private CancellationTokenSource BeginEnable(CancellationToken cancellationToken)
    {
        var enableCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            _lifetime.Token,
            cancellationToken
        );

        lock (_enableCancellationLock)
        {
            _enableCancellation = enableCancellation;
        }

        return enableCancellation;
    }

    private void EndEnable(CancellationTokenSource enableCancellation)
    {
        lock (_enableCancellationLock)
        {
            if (ReferenceEquals(_enableCancellation, enableCancellation))
            {
                _enableCancellation = null;
            }
        }

        enableCancellation.Dispose();
    }

    private void CancelPendingEnable()
    {
        lock (_enableCancellationLock)
        {
            try
            {
                _enableCancellation?.Cancel();
            }
            catch (ObjectDisposedException) { }
        }
    }

    private async Task EnableRoutingAsync(CancellationToken cancellationToken)
    {
        // Только полная готовность релея: _voiceGuildId может остаться выставленным
        // после отменённого входа, и тогда попытку нужно повторить, а не пропускать.
        if (IsVoiceRoutingEnabled)
        {
            return;
        }

        var guildId = gatewayService.GetGuildIdWithChannel(
            _configuration.TtsRelayTargetVoiceChannelId
        );
        if (guildId is null)
        {
            logger.LogError(
                "Не удалось определить гильдию голосового канала {ChannelId}",
                _configuration.TtsRelayTargetVoiceChannelId
            );
            return;
        }

        var botUserId = ResolveBotUserId();
        if (string.IsNullOrWhiteSpace(botUserId))
        {
            logger.LogError("Не удалось определить id бота Discord для подключения к Lavalink");
            return;
        }

        if (!await _lavalink.ConnectAsync(botUserId, cancellationToken))
        {
            logger.LogError("Узел Lavalink не готов принимать команды");
            return;
        }

        // Гильдия фиксируется до входа: если вход отменят посередине, teardown
        // должен знать, откуда выводить бота, иначе он остался бы в канале-сироте.
        _voiceGuildId = guildId.Value;

        DiscordVoiceSession? session;
        try
        {
            session = await gatewayService.JoinVoiceChannelAsync(
                guildId.Value,
                _configuration.TtsRelayTargetVoiceChannelId,
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Отмена придёт в teardown, который знает _voiceGuildId.
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка входа в голосовой канал {ChannelId} гильдии {GuildId}",
                _configuration.TtsRelayTargetVoiceChannelId,
                guildId.Value
            );
            LogVoiceConnectedFailure();
            await TeardownAsync("voice-join-failed", CancellationToken.None);
            return;
        }

        if (session is null)
        {
            logger.LogError(
                "Discord не подтвердил вход бота в голосовой канал {ChannelId} гильдии {GuildId}",
                _configuration.TtsRelayTargetVoiceChannelId,
                guildId.Value
            );
            LogVoiceConnectedFailure();
            await TeardownAsync("voice-join-failed", CancellationToken.None);
            return;
        }

        if (
            !await _lavalink.SendVoiceUpdateAsync(
                guildId.Value,
                _configuration.TtsRelayTargetVoiceChannelId,
                session.SessionId,
                session.Token,
                session.Endpoint,
                cancellationToken
            )
        )
        {
            logger.LogError("Lavalink отклонил voice-сессию для гильдии {GuildId}", guildId.Value);
            LogVoiceConnectedFailure();
            await TeardownAsync("voice-update-failed", CancellationToken.None);
            return;
        }

        LogActivity(
            "voice-connected",
            BusinessActivityOutcome.Succeeded,
            "бот подключился к голосовому каналу"
        );

        if (!await ConnectHubAsync(cancellationToken))
        {
            logger.LogError("Discord не подключился к хабу TTS: релей остаётся выключенным");
            await TeardownAsync("hub-connect-failed", CancellationToken.None);
            return;
        }

        SetRouting(true);
    }

    /// <summary>
    /// Выключает релей и снимает временные соединения. Вызывается под
    /// <see cref="_stateLock"/>.
    /// </summary>
    private async Task TeardownAsync(string reason, CancellationToken cancellationToken)
    {
        logger.LogDebug("Discord TTS relay: завершаю маршрутизацию ({Reason})", reason);

        ClearQueue();
        StopCurrentPlayback();
        SetRouting(false, reason);

        var guildId = _voiceGuildId;
        _voiceGuildId = null;

        if (guildId is { } guild)
        {
            await StopAndDestroyAsync(guild, cancellationToken);
            await LeaveGuildVoiceAsync(guild);
        }

        await DisconnectHubAsync(cancellationToken);
    }

    private async Task StopAndDestroyAsync(ulong guildId, CancellationToken cancellationToken)
    {
        try
        {
            await _lavalink.StopAsync(guildId, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Не удалось остановить воспроизведение Lavalink в гильдии {GuildId}",
                guildId
            );
        }

        try
        {
            await _lavalink.DestroyAsync(guildId, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Не удалось уничтожить плеер Lavalink в гильдии {GuildId}",
                guildId
            );
        }
    }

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

    private async Task<bool> ConnectHubAsync(CancellationToken cancellationToken)
    {
        var started = false;
        try
        {
            started = await _ttsHubClient
                .ConnectAsync(cancellationToken)
                .WaitAsync(HubConnectTimeout, cancellationToken);
        }
        catch (TimeoutException)
        {
            logger.LogError(
                "Подключение Discord к хабу TTS не завершилось за {Seconds} секунд",
                HubConnectTimeout.TotalSeconds
            );
            return false;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка подключения Discord к хабу TTS");
            return false;
        }

        if (started)
        {
            try
            {
                ApplyHubState(
                    await _ttsHubClient.GetStateAsync(cancellationToken).WaitAsync(HubStateTimeout)
                );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Не удалось запросить состояние плеера TTS");
            }

            LogActivity(
                "hub-connected",
                BusinessActivityOutcome.Succeeded,
                "подключился к хабу TTS"
            );
        }

        return _ttsHubClient.IsConnected;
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
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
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

    private void LogVoiceConnectedFailure() =>
        LogActivity(
            "voice-connected",
            BusinessActivityOutcome.Failed,
            "не удалось подключиться к голосовому каналу"
        );

    private void HandleHubAudio(TtsAudioReadyMessage message)
    {
        try
        {
            if (message.Wav is null || message.Wav.Length == 0)
            {
                return;
            }

            if (!IsVoiceRoutingEnabled || _isHubMuted)
            {
                logger.LogDebug("Discord TTS relay: аудио отброшено, маршрутизация выключена");
                return;
            }

            _audioBuffer.Put(message.Id, message.Wav);
            Enqueue(new PlaybackItem(message.Id, BuildAudioUrl(message.Id), message.DurationMs));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Ошибка приёма аудио из хаба TTS");
        }
    }

    private void HandleHubStopped()
    {
        _isHubMuted = true;
        _ = StopPlaybackAsync();
    }

    private void HandleHubStateChanged(bool isStopped)
    {
        _isHubMuted = isStopped;
        if (isStopped)
        {
            _ = StopPlaybackAsync();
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

    private void ApplyHubState(TtsPlaybackState? state)
    {
        if (state is null)
        {
            return;
        }

        _isHubMuted = state.IsStopped;
        if (_isHubMuted)
        {
            _ = StopPlaybackAsync();
        }
    }

    private async Task StopPlaybackAsync()
    {
        ClearQueue();
        StopCurrentPlayback();

        if (_voiceGuildId is not { } guildId)
        {
            return;
        }

        try
        {
            await _lavalink.StopAsync(guildId, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Не удалось остановить воспроизведение Lavalink в гильдии {GuildId}",
                guildId
            );
        }
    }

    private string BuildAudioUrl(string id) => $"{_endpoints.Discord.TrimEnd('/')}/tts/audio/{id}";

    private async Task MonitorRoutingStateAsync(CancellationToken cancellationToken)
    {
        using var periodicTimer = new PeriodicTimer(RoutingRefreshInterval);

        while (await periodicTimer.WaitForNextTickAsync(cancellationToken))
        {
            await RefreshRoutingStateAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Обработчик gateway только сигналит и сразу возвращает управление:
    /// вход в канал и teardown — сетевые операции на десятки секунд, и держать
    /// на них последовательный dispatch DSharpPlus нельзя. Отмена незавершённого
    /// входа — локальная операция, поэтому выполняется сразу.
    /// </summary>
    private Task HandleVoiceStateUpdatedAsync(DiscordClient client, VoiceStateUpdatedEventArgs args)
    {
        if (
            _configuration.TtsRelayTargetUserId != 0
            && args.UserId == _configuration.TtsRelayTargetUserId
        )
        {
            if (args.ChannelId == _configuration.TtsRelayTargetVoiceChannelId)
            {
                QueueBackgroundWork(RefreshRoutingStateAsync);
            }
            else
            {
                CancelPendingEnable();
                QueueBackgroundWork(ct => LeaveVoiceChannelAsync(TargetLeftTeardownReason, ct));
            }

            return Task.CompletedTask;
        }

        if (
            client.CurrentUser is { } currentUser
            && args.UserId == currentUser.Id
            && args.ChannelId is null
            && (_voiceGuildId is not null || IsVoiceRoutingEnabled)
        )
        {
            // Бота выкинули из канала или он отключился на стороне Discord.
            CancelPendingEnable();
            QueueBackgroundWork(ct => LeaveVoiceChannelAsync(BotLeftTeardownReason, ct));
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Ставит работу в фоновую очередь, сохраняя порядок событий: каждая
    /// следующая задача ждёт предыдущую, поэтому «вошёл» не обгоняет «вышел».
    /// Ошибки логируются здесь и не теряются; отмена по <see cref="_lifetime"/>
    /// штатна.
    /// </summary>
    private void QueueBackgroundWork(Func<CancellationToken, Task> work)
    {
        lock (_backgroundWorkLock)
        {
            _backgroundWork = RunAfterAsync(_backgroundWork, work);
        }
    }

    private async Task RunAfterAsync(Task previous, Func<CancellationToken, Task> work)
    {
        try
        {
            await previous;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            logger.LogDebug(
                ex,
                "Предыдущая фоновая задача Discord TTS relay завершилась с ошибкой"
            );
        }

        try
        {
            if (!_lifetime.IsCancellationRequested)
            {
                await work(_lifetime.Token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            logger.LogError(ex, "Фоновая задача Discord TTS relay завершилась с ошибкой");
        }
    }

    private async Task PlaybackLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var item in _queue.Reader.ReadAllAsync(cancellationToken))
            {
                using var playbackCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken
                );
                lock (_playbackCancellationLock)
                {
                    _playbackCancellation = playbackCancellation;
                }

                try
                {
                    await PlayItemAsync(item, playbackCancellation.Token);
                }
                catch (OperationCanceledException)
                    when (playbackCancellation.IsCancellationRequested) { }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Ошибка воспроизведения TTS в Discord voice");
                    LogActivity(
                        "playback-failed",
                        BusinessActivityOutcome.Failed,
                        "не удалось воспроизвести фразу TTS в голосовом канале"
                    );
                }
                finally
                {
                    lock (_playbackCancellationLock)
                    {
                        if (ReferenceEquals(_playbackCancellation, playbackCancellation))
                        {
                            _playbackCancellation = null;
                        }
                    }
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            logger.LogError(ex, "Очередь воспроизведения Discord TTS остановилась с ошибкой");
        }
    }

    private async Task PlayItemAsync(PlaybackItem item, CancellationToken cancellationToken)
    {
        if (!IsVoiceRoutingEnabled || _isHubMuted || _voiceGuildId is not { } guildId)
        {
            return;
        }

        var encoded = await _lavalink.LoadTrackAsync(item.Url, cancellationToken);
        if (string.IsNullOrWhiteSpace(encoded))
        {
            logger.LogWarning(
                "Lavalink не вернул трек для фразы TTS {PhraseId}: фраза пропущена",
                item.Id
            );
            return;
        }

        if (!IsVoiceRoutingEnabled || _isHubMuted)
        {
            return;
        }

        await _lavalink.PlayAsync(guildId, encoded, cancellationToken);
        await Task.Delay(GetPlaybackDelay(item.DurationMs), cancellationToken);
    }

    private static TimeSpan GetPlaybackDelay(int durationMs) =>
        TimeSpan.FromMilliseconds(Math.Max(0, durationMs) + PlaybackTailMilliseconds);

    private void Enqueue(PlaybackItem item)
    {
        lock (_queueLock)
        {
            if (!_queue.Writer.TryWrite(item))
            {
                logger.LogWarning("Discord TTS relay: очередь закрыта, фрагмент отброшен");
            }
        }
    }

    private void ClearQueue()
    {
        lock (_queueLock)
        {
            while (_queue.Reader.TryRead(out _)) { }
        }
    }

    private void StopCurrentPlayback()
    {
        lock (_playbackCancellationLock)
        {
            try
            {
                _playbackCancellation?.Cancel();
            }
            catch (ObjectDisposedException) { }
        }
    }

    internal void SetRouting(bool enabled, string? reason = null)
    {
        if (_isVoiceRoutingEnabled == enabled)
        {
            return;
        }

        _isVoiceRoutingEnabled = enabled;

        LogActivity(
            enabled ? "relay-enabled" : "relay-disabled",
            BusinessActivityOutcome.Succeeded,
            enabled
                ? "включил релей TTS в голосовой канал"
                : "выключил релей TTS в голосовом канале",
            reason
        );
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

    private sealed record PlaybackItem(string Id, string Url, int DurationMs);
}
