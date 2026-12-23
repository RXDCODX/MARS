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
using static MARS.Shared.Constants.Discord.DiscordTtsVoiceRelayServiceConstants;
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
/// <para>
/// Переподключение узла Lavalink даёт новый <c>sessionId</c> и теряет плееры,
/// поэтому релей замечает смену сессии и пересоздаёт плеер, передав узлу
/// последнюю voice-сессию Discord. Пока бот в канале, она ещё действует;
/// если узел её отверг, бот выходит и входит заново за свежими
/// <c>token</c>/<c>endpoint</c>. Фразы, пришедшие во время восстановления,
/// играются после него.
/// </para>
/// </remarks>
public class DiscordTtsVoiceRelayService(
    IDiscordGatewayService gatewayService,
    ITtsHubClient ttsHubClient,
    ILavalinkNodeClient lavalink,
    ITtsAudioBuffer audioBuffer,
    IOptionsMonitor<DiscordConfiguration> configuration,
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

    /// <summary>
    /// Запас ожидания <c>TrackEndEvent</c> сверх расчётной длительности фразы:
    /// узел успевает доиграть трек и прислать событие.
    /// </summary>
    private const int TrackEndTimeoutMarginMilliseconds = 3000;

    /// <summary>Пауза между неудачными установками голосовой сессии до лимита.</summary>
    internal TimeSpan VoiceSessionBackoff { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Пауза после исчерпания <see cref="MaxConsecutiveVoiceSessionFailures"/>:
    /// без неё монитор входил бы и выходил из канала бесконечно.
    /// </summary>
    internal TimeSpan VoiceSessionCooldown { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Причина teardown: целевой пользователь ушёл из канала.</summary>
    private const string TargetLeftTeardownReason = "target-left";

    /// <summary>Причина teardown: бота вывели из канала на стороне Discord.</summary>
    private const string BotLeftTeardownReason = "bot-left";

    private static readonly TimeSpan RoutingRefreshInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan HubConnectTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan HubStateTimeout = TimeSpan.FromSeconds(5);

    private readonly IOptionsMonitor<DiscordConfiguration> _configuration = configuration;
    private readonly ServiceEndpoints _endpoints = endpoints.Value;
    private readonly ITtsHubClient _ttsHubClient = ttsHubClient;
    private readonly ILavalinkNodeClient _lavalink = lavalink;
    private readonly ITtsAudioBuffer _audioBuffer = audioBuffer;
    private readonly SemaphoreSlim _stateLock = new(1, 1);
    private readonly Lock _queueLock = new();
    private readonly Lock _playbackCancellationLock = new();
    private readonly Lock _enableCancellationLock = new();
    private readonly Lock _backgroundWorkLock = new();
    private readonly Lock _recoveryGateLock = new();
    private readonly Lock _trackEndLock = new();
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
    private TaskCompletionSource? _recoveryGate;
    private TrackEndWait? _trackEndWait;
    private int _queuedPhrases;
    private int _recoveryQueued;
    private int _consecutiveVoiceSessionFailures;
    private long _voiceSessionCooldownUntilTick;
    private int _trackEndFallbackWarned;

    /// <summary>
    /// sessionId узла, к которой привязан текущий плеер. Смена означает, что
    /// узел переподключился и плееры прошлой сессии потеряны.
    /// </summary>
    private volatile string? _boundNodeSessionId;

    /// <summary>
    /// Гильдия, в которой бот входит или уже вошёл в голосовой канал.
    /// Выставляется до входа, чтобы отмена посередине (например, уход
    /// пользователя) всё равно знала, откуда выводить бота.
    /// </summary>
    private ulong? _voiceGuildId;

    private volatile bool _isVoiceRoutingEnabled;
    private volatile bool _isHubMuted;
    private volatile string? _lastRelayError;

    public bool IsVoiceRoutingEnabled => _isVoiceRoutingEnabled;

    public TtsRelayStatus GetStatus() =>
        new(
            IsVoiceRoutingEnabled,
            gatewayService.IsConnected,
            _lavalink.IsConnected,
            _ttsHubClient.IsConnected,
            IsTargetUserInTargetChannel(),
            _voiceGuildId is not null,
            _lastRelayError
        );

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (
            _configuration.CurrentValue.TtsRelayTargetUserId == 0
            || _configuration.CurrentValue.TtsRelayTargetVoiceChannelId == 0
        )
        {
            logger.LogWarning(
                "Discord TTS relay не настроен: задайте TtsRelayTargetUserId и TtsRelayTargetVoiceChannelId"
            );
        }

        gatewayService.RegisterVoiceStateUpdatedHandler(HandleVoiceStateUpdatedAsync);
        _lavalink.NodeReady += HandleNodeReady;
        _lavalink.TrackEnded += HandleTrackEnded;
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
            catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
            {
                // Штатная отмена монитора при остановке сервиса (_lifetime уже отменён).
            }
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
            catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
            {
                // Штатная отмена очереди воспроизведения при остановке сервиса.
            }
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

        _lavalink.NodeReady -= HandleNodeReady;
        _lavalink.TrackEnded -= HandleTrackEnded;
        _ttsHubClient.AudioReceived -= HandleHubAudio;
        _ttsHubClient.Stopped -= HandleHubStopped;
        _ttsHubClient.StateChanged -= HandleHubStateChanged;
        _ttsHubClient.Reconnected -= HandleHubReconnected;

        // Teardown выполняется и без блокировки: хост останавливается, а
        // остановка узла, выход из канала и отключение хаба идемпотентны,
        // поэтому лучше отпустить соединения, чем ждать зависший вход.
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
        var userId = _configuration.CurrentValue.TtsRelayTargetUserId;
        var channelId = _configuration.CurrentValue.TtsRelayTargetVoiceChannelId;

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

            // После серии неудачных восстановлений релей не включается заново
            // сразу: иначе монитор входил бы и выходил из канала бесконечно.
            // Пауза снимается сама, следующая попытка — после неё.
            if (IsVoiceSessionCooldownActive())
            {
                logger.LogDebug(
                    "Discord TTS relay: восстановление Lavalink на паузе, включение отложено"
                );
                return;
            }

            enableCancellation = BeginEnable(cancellationToken);
            await EnableRoutingAsync(enableCancellation.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Вызывающий отменил обновление (остановка или уход пользователя) — штатно.
        }
        catch (OperationCanceledException)
        {
            // Вход отменён выходом из канала или остановкой: это штатный
            // сценарий, а частично поднятое состояние снимет следующий teardown.
        }
        catch (Exception ex)
        {
            _lastRelayError = ex.Message;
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
            catch (ObjectDisposedException)
            {
                // CTS уже завершён и освобождён параллельным EndEnable — отменять нечего.
            }
        }
    }

    /// <summary>
    /// Узел прислал <c>ready</c>. Обработчик работает на receive-loop узла,
    /// поэтому только сверяет идентификаторы и ставит восстановление в очередь:
    /// вход в канал и voice update занимают секунды, и держать на них сокет
    /// нельзя.
    /// </summary>
    private void HandleNodeReady(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || !_isVoiceRoutingEnabled)
        {
            return;
        }

        if (string.Equals(sessionId, _boundNodeSessionId, StringComparison.Ordinal))
        {
            return;
        }

        if (IsVoiceSessionCooldownActive())
        {
            // Узел переподключается чаще, чем успевает восстановиться плеер:
            // не запускаем восстановление, пока пауза не истечёт.
            logger.LogDebug(
                "Lavalink: ready {SessionId} пропущен, восстановление на паузе",
                sessionId
            );
            return;
        }

        if (Interlocked.Exchange(ref _recoveryQueued, 1) != 0)
        {
            // Восстановление уже стоит в очереди или идёт: оно возьмёт
            // актуальный sessionId узла, поэтому второй ready не нужен.
            return;
        }

        QueueBackgroundWork(RunQueuedRecoveryAsync);
    }

    private async Task RunQueuedRecoveryAsync(CancellationToken cancellationToken)
    {
        try
        {
            await RecoverNodeSessionAsync(cancellationToken);
        }
        finally
        {
            Interlocked.Exchange(ref _recoveryQueued, 0);
        }

        // Пока восстанавливались, узел мог переподключиться ещё раз: тогда
        // ready был отброшен, а плеер снова потерян. Сверяемся с актуальным
        // sessionId и повторяем, пока он не совпадёт с привязанным.
        var currentNodeSessionId = _lavalink.SessionId;
        if (
            _isVoiceRoutingEnabled
            && _voiceGuildId is not null
            && _lavalink.IsConnected
            && !string.IsNullOrWhiteSpace(currentNodeSessionId)
            && !string.Equals(currentNodeSessionId, _boundNodeSessionId, StringComparison.Ordinal)
        )
        {
            HandleNodeReady(currentNodeSessionId);
        }
    }

    /// <summary>
    /// Пересоздаёт плеер после переподключения узла: узел получил новый
    /// sessionId и потерял плееры, а у релея осталась последняя voice-сессия
    /// Discord. Восстановление сначала передаёт эту сессию новой сессии узла:
    /// пока бот в канале, её <c>token</c>/<c>endpoint</c> ещё действуют.
    /// Если сессии нет или узел её отверг — бот выходит из канала и входит
    /// заново, за свежей парой событий gateway.
    /// </summary>
    /// <remarks>
    /// Идемпотентно: если сессия узла уже привязана к плееру, ничего не делает.
    /// Отмена (уход пользователя, остановка хоста) штатна и передаётся teardown.
    /// </remarks>
    internal async Task<bool> RecoverNodeSessionAsync(CancellationToken cancellationToken = default)
    {
        if (!_isVoiceRoutingEnabled)
        {
            return false;
        }

        // На время восстановления очередь ждёт: фразы, пришедшие в этот
        // момент, не теряются и играются после него.
        BeginRecovery();

        CancellationTokenSource? enableCancellation = null;
        var recovered = false;
        try
        {
            await _stateLock.WaitAsync(cancellationToken);
            try
            {
                enableCancellation = BeginEnable(cancellationToken);
                StopCurrentPlayback();
                recovered = await RecoverPlayerAsync(enableCancellation.Token);
            }
            finally
            {
                _stateLock.Release();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Остановка сервиса — штатно.
        }
        catch (OperationCanceledException)
        {
            // Отмена уходом пользователя: teardown выполнит LeaveVoiceChannelAsync.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка восстановления голосовой сессии Lavalink");
            RecordVoiceSessionFailure();
            await DisableRelayAfterRecoveryFailureAsync("lavalink-recovery-failed");
        }
        finally
        {
            if (enableCancellation is not null)
            {
                EndEnable(enableCancellation);
            }

            EndRecovery();
        }

        return recovered;
    }

    /// <summary>Вызывается под <see cref="_stateLock"/>.</summary>
    private async Task<bool> RecoverPlayerAsync(CancellationToken cancellationToken)
    {
        if (!IsVoiceRoutingEnabled)
        {
            return false;
        }

        var nodeSessionId = _lavalink.SessionId;
        if (string.IsNullOrWhiteSpace(nodeSessionId) || !_lavalink.IsConnected)
        {
            // Узел снова не готов: следующий ready запустит восстановление
            // заново. Релей не выключаем — голосовая сессия Discord ещё жива,
            // а полное включение сломало бы её без нужды.
            logger.LogWarning("Lavalink: узел снова не готов, восстановление отложено");
            return false;
        }

        if (string.Equals(nodeSessionId, _boundNodeSessionId, StringComparison.Ordinal))
        {
            // Плеер уже создан в этой сессии узла: повторный ready ничего не меняет.
            return true;
        }

        if (_voiceGuildId is not { } guildId)
        {
            return false;
        }

        logger.LogWarning(
            "Lavalink: плеер гильдии {GuildId} потерян после переподключения узла, восстанавливаю голосовую сессию",
            guildId
        );

        // Пока бот остаётся в канале, Discord не отзывает voice-сессию:
        // token/endpoint остаются действительными для новой сессии узла.
        // Повторный op 4 в тот же канал новых событий не приносит (Discord
        // считает голосовое состояние неизменным), поэтому сначала пробуем
        // последнюю полученную сессию.
        var cached = gatewayService.GetCachedVoiceSession(guildId);
        if (
            cached is not null
            && cached.ChannelId == _configuration.CurrentValue.TtsRelayTargetVoiceChannelId
        )
        {
            if (
                await _lavalink.SendVoiceUpdateAsync(
                    guildId,
                    _configuration.CurrentValue.TtsRelayTargetVoiceChannelId,
                    cached.SessionId,
                    cached.Token,
                    cached.Endpoint,
                    cancellationToken
                )
            )
            {
                // Пока шёл voice update, узел мог переподключиться ещё раз:
                // фиксируем фактическую сессию, иначе следующий ready запустит
                // восстановление уже пересозданного плеера.
                _boundNodeSessionId = _lavalink.SessionId;
                ResetVoiceSessionFailures();
                logger.LogInformation(
                    "Lavalink: голосовая сессия гильдии {GuildId} восстановлена из последней сессии",
                    guildId
                );
                LogActivity(
                    "voice-restored",
                    BusinessActivityOutcome.Succeeded,
                    "восстановил голосовую сессию после переподключения узла Lavalink"
                );
                return true;
            }

            logger.LogWarning(
                "Lavalink: узел отверг последнюю voice-сессию гильдии {GuildId}, перезахожу в канал",
                guildId
            );
        }
        else
        {
            logger.LogInformation(
                "Lavalink: последней voice-сессии гильдии {GuildId} нет, перезахожу в канал",
                guildId
            );
        }

        // Узел не принял сохранённую сессию: выходим из канала, чтобы Discord
        // выдал новую пару VOICE_STATE_UPDATE + VOICE_SERVER_UPDATE на вход.
        await StopAndDestroyAsync(guildId, CancellationToken.None);
        gatewayService.ClearVoiceSessionCache(guildId);
        await gatewayService.SendVoiceLeaveAsync(guildId, CancellationToken.None);

        DiscordVoiceSession? session;
        try
        {
            session = await gatewayService.JoinVoiceChannelAsync(
                guildId,
                _configuration.CurrentValue.TtsRelayTargetVoiceChannelId,
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка повторного входа в голосовой канал {ChannelId} при восстановлении",
                _configuration.CurrentValue.TtsRelayTargetVoiceChannelId
            );
            return await FailRecoveryAsync("повторный вход завершился ошибкой");
        }

        if (session is null)
        {
            return await FailRecoveryAsync("Discord не подтвердил повторный вход");
        }

        // Вход в канал занимает до 20 секунд: за это время узел мог
        // переподключиться ещё раз. Тогда voice update откладывается до
        // следующего ready, а не выключает релей.
        var targetNodeSessionId = _lavalink.SessionId;
        if (string.IsNullOrWhiteSpace(targetNodeSessionId) || !_lavalink.IsConnected)
        {
            logger.LogWarning("Lavalink: узел снова не готов, восстановление отложено");
            return false;
        }

        if (
            !await _lavalink.SendVoiceUpdateAsync(
                guildId,
                _configuration.CurrentValue.TtsRelayTargetVoiceChannelId,
                session.SessionId,
                session.Token,
                session.Endpoint,
                cancellationToken
            )
        )
        {
            return await FailRecoveryAsync("узел отклонил voice-сессию");
        }

        // Сессия узла могла смениться, пока шли вход и voice update: плеер
        // создан в текущей, поэтому привязываемся к ней, а не к снимку до входа.
        _boundNodeSessionId = _lavalink.SessionId;
        ResetVoiceSessionFailures();
        logger.LogInformation(
            "Lavalink: голосовая сессия гильдии {GuildId} восстановлена",
            guildId
        );
        LogActivity(
            "voice-restored",
            BusinessActivityOutcome.Succeeded,
            "восстановил голосовую сессию после переподключения узла Lavalink"
        );
        return true;
    }

    /// <summary>
    /// Восстановление не удалось: релей выключается, висящая очередь
    /// отбрасывается с предупреждением, а монитор через несколько секунд
    /// повторит полное включение с нуля.
    /// </summary>
    /// <remarks>Вызывается под <see cref="_stateLock"/>.</remarks>
    private async Task<bool> FailRecoveryAsync(string details)
    {
        logger.LogWarning(
            "Lavalink: не удалось восстановить голосовую сессию ({Details}); релей выключается, отброшено фраз: {QueuedPhrases}",
            details,
            GetQueuedPhraseCount()
        );
        RecordVoiceSessionFailure();
        await TeardownAsync("lavalink-recovery-failed", CancellationToken.None);
        return false;
    }

    /// <summary>
    /// Установить голосовую сессию не удалось: считаем серию и назначаем паузу,
    /// чтобы не дёргать вход и выход из канала каждые несколько секунд. Пауза
    /// снимается сама, следующая попытка запускается монитором после её
    /// окончания.
    /// </summary>
    private void RecordVoiceSessionFailure()
    {
        var failures = Interlocked.Increment(ref _consecutiveVoiceSessionFailures);
        var delay =
            failures >= MaxConsecutiveVoiceSessionFailures
                ? VoiceSessionCooldown
                : VoiceSessionBackoff;
        Interlocked.Exchange(
            ref _voiceSessionCooldownUntilTick,
            Environment.TickCount64 + (long)delay.TotalMilliseconds
        );

        if (failures >= MaxConsecutiveVoiceSessionFailures)
        {
            logger.LogWarning(
                "Lavalink: не удалось установить голосовую сессию {Failures} раз подряд; следующая попытка не раньше чем через {Delay}. Проверьте узел Lavalink и состояние бота в канале",
                failures,
                delay
            );
            LogActivity(
                "voice-restored",
                BusinessActivityOutcome.Failed,
                "повторные попытки восстановить голосовую сессию Lavalink приостановлены"
            );
        }
    }

    private void ResetVoiceSessionFailures()
    {
        Interlocked.Exchange(ref _consecutiveVoiceSessionFailures, 0);
        Interlocked.Exchange(ref _voiceSessionCooldownUntilTick, 0);
    }

    private bool IsVoiceSessionCooldownActive()
    {
        var until = Interlocked.Read(ref _voiceSessionCooldownUntilTick);
        return until != 0 && Environment.TickCount64 < until;
    }

    private async Task DisableRelayAfterRecoveryFailureAsync(string reason)
    {
        var lockTaken = await _stateLock.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            if (_isVoiceRoutingEnabled)
            {
                await TeardownAsync(reason, CancellationToken.None);
            }
        }
        finally
        {
            if (lockTaken)
            {
                _stateLock.Release();
            }
        }
    }

    private void BeginRecovery()
    {
        lock (_recoveryGateLock)
        {
            _recoveryGate ??= new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
        }
    }

    private void EndRecovery()
    {
        TaskCompletionSource? gate;
        lock (_recoveryGateLock)
        {
            gate = _recoveryGate;
            _recoveryGate = null;
        }

        gate?.TrySetResult();
    }

    /// <summary>
    /// Ждёт завершения восстановления. Повторная проверка в цикле нужна,
    /// потому что следующее восстановление может начаться сразу после
    /// открытия предыдущего шлюза.
    /// </summary>
    private async Task WaitForRecoveryAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            Task? gate;
            lock (_recoveryGateLock)
            {
                gate = _recoveryGate?.Task;
            }

            if (gate is null)
            {
                return;
            }

            await gate.WaitAsync(cancellationToken);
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
            _configuration.CurrentValue.TtsRelayTargetVoiceChannelId
        );
        if (guildId is null)
        {
            logger.LogError(
                "Не удалось определить гильдию голосового канала {ChannelId}",
                _configuration.CurrentValue.TtsRelayTargetVoiceChannelId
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

        // Плеер создаётся в текущей сессии узла. Если во время входа узел
        // переподключится, sessionId разойдётся с этим значением, и NodeReady
        // запустит восстановление.
        _boundNodeSessionId = _lavalink.SessionId;

        // Гильдия фиксируется до входа: если вход отменят посередине, teardown
        // должен знать, откуда выводить бота, иначе он остался бы в канале-сироте.
        _voiceGuildId = guildId.Value;

        DiscordVoiceSession? session;
        try
        {
            session = await gatewayService.JoinVoiceChannelAsync(
                guildId.Value,
                _configuration.CurrentValue.TtsRelayTargetVoiceChannelId,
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
                _configuration.CurrentValue.TtsRelayTargetVoiceChannelId,
                guildId.Value
            );
            LogVoiceConnectedFailure();
            RecordVoiceSessionFailure();
            await TeardownAsync("voice-join-failed", CancellationToken.None);
            return;
        }

        if (session is null)
        {
            logger.LogError(
                "Discord не подтвердил вход бота в голосовой канал {ChannelId} гильдии {GuildId}",
                _configuration.CurrentValue.TtsRelayTargetVoiceChannelId,
                guildId.Value
            );
            LogVoiceConnectedFailure();
            RecordVoiceSessionFailure();
            await TeardownAsync("voice-join-failed", CancellationToken.None);
            return;
        }

        if (
            !await _lavalink.SendVoiceUpdateAsync(
                guildId.Value,
                _configuration.CurrentValue.TtsRelayTargetVoiceChannelId,
                session.SessionId,
                session.Token,
                session.Endpoint,
                cancellationToken
            )
        )
        {
            logger.LogError("Lavalink отклонил voice-сессию для гильдии {GuildId}", guildId.Value);
            LogVoiceConnectedFailure();
            RecordVoiceSessionFailure();
            await TeardownAsync("voice-update-failed", CancellationToken.None);
            return;
        }

        // Вход в канал занимает до 20 секунд, и за это время узел мог получить
        // новый sessionId. Плеер создан в текущей сессии, поэтому привязываемся
        // к ней, а не к снимку, взятому до входа.
        _boundNodeSessionId = _lavalink.SessionId;
        ResetVoiceSessionFailures();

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
        _boundNodeSessionId = null;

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
                _configuration.CurrentValue.TtsRelayTargetVoiceChannelId
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Не удалось попросить Discord отключить бота от голосового канала {ChannelId}",
                _configuration.CurrentValue.TtsRelayTargetVoiceChannelId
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
            _configuration.CurrentValue.TtsRelayTargetUserId != 0
            && args.UserId == _configuration.CurrentValue.TtsRelayTargetUserId
        )
        {
            if (args.ChannelId == _configuration.CurrentValue.TtsRelayTargetVoiceChannelId)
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
    /// </summary>
    /// <remarks>
    /// Под блокировкой только снимается хвост очереди и подставляется новая
    /// ячейка-«завершитель»; сам <see cref="RunAfterAsync"/> запускается вне
    /// блокировки. Иначе задача, которой нечего ждать, выполнялась бы прямо
    /// внутри <c>lock</c> и могла задержать обработчик gateway или монитор.
    /// </remarks>
    private void QueueBackgroundWork(Func<CancellationToken, Task> work)
    {
        Task previous;
        TaskCompletionSource completion;

        lock (_backgroundWorkLock)
        {
            previous = _backgroundWork;
            completion = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            _backgroundWork = completion.Task;
        }

        _ = RunAfterAsync(previous, work, completion);
    }

    private async Task RunAfterAsync(
        Task previous,
        Func<CancellationToken, Task> work,
        TaskCompletionSource completion
    )
    {
        try
        {
            try
            {
                await previous;
            }
            catch (OperationCanceledException)
            {
                // Предыдущая задача-завершитель не отменяется; оставлено на случай внешней отмены.
            }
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
            catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
            {
                // Штатная отмена фоновой задачи при остановке сервиса.
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Фоновая задача Discord TTS relay завершилась с ошибкой");
            }
        }
        finally
        {
            completion.TrySetResult();
        }
    }

    private async Task PlaybackLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (await _queue.Reader.WaitToReadAsync(cancellationToken))
            {
                // Шлюз восстановления проверяется до извлечения фразы: так
                // дождавшаяся своего часа фраза не теряется, даже если
                // восстановление начнётся в этот момент.
                await WaitForRecoveryAsync(cancellationToken);

                if (!TryDequeue(out var item))
                {
                    continue;
                }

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
                    when (playbackCancellation.IsCancellationRequested)
                {
                    // Текущее воспроизведение остановлено teardown или восстановлением — штатно.
                }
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
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Штатная остановка очереди при отмене сервиса.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Очередь воспроизведения Discord TTS остановилась с ошибкой");
        }
    }

    private async Task PlayItemAsync(PlaybackItem item, CancellationToken cancellationToken)
    {
        await WaitForRecoveryAsync(cancellationToken);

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

        // Пока грузили трек, могло начаться восстановление: следующий play
        // должен уйти уже в пересозданный плеер.
        await WaitForRecoveryAsync(cancellationToken);

        if (!IsVoiceRoutingEnabled || _isHubMuted)
        {
            return;
        }

        await PlayAndWaitForTrackEndAsync(item, guildId, encoded, cancellationToken);
    }

    /// <summary>
    /// Играет трек и ждёт <c>TrackEndEvent</c>: пауза по расчётной длительности
    /// обрезала бы хвост фразы и копила дрейф между фразами.
    /// </summary>
    /// <remarks>
    /// Если узел не прислал событие (старая версия, потеря события), остаётся
    /// прежняя пауза <c>durationMs + 300</c> мс, чтобы очередь не встала.
    /// </remarks>
    private async Task PlayAndWaitForTrackEndAsync(
        PlaybackItem item,
        ulong guildId,
        string encoded,
        CancellationToken cancellationToken
    )
    {
        var trackEnd = new TrackEndWait(
            guildId,
            item.Url,
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
        );

        lock (_trackEndLock)
        {
            _trackEndWait = trackEnd;
        }

        try
        {
            await _lavalink.PlayAsync(guildId, encoded, cancellationToken);

            try
            {
                await trackEnd.Completion.Task.WaitAsync(
                    GetTrackEndTimeout(item.DurationMs),
                    cancellationToken
                );
            }
            catch (TimeoutException)
            {
                var timeout = GetTrackEndTimeout(item.DurationMs);
                if (Interlocked.Exchange(ref _trackEndFallbackWarned, 1) == 0)
                {
                    logger.LogWarning(
                        "Lavalink не прислал TrackEndEvent для фразы TTS {PhraseId} за {Timeout}: пауза по расчётной длительности. Дальнейшие такие случаи пишутся в debug",
                        item.Id,
                        timeout
                    );
                }
                else
                {
                    logger.LogDebug(
                        "Lavalink не прислал TrackEndEvent для фразы TTS {PhraseId} за {Timeout}: пауза по расчётной длительности",
                        item.Id,
                        timeout
                    );
                }

                await Task.Delay(GetPlaybackDelay(item.DurationMs), cancellationToken);
            }
        }
        finally
        {
            lock (_trackEndLock)
            {
                if (ReferenceEquals(_trackEndWait, trackEnd))
                {
                    _trackEndWait = null;
                }
            }
        }
    }

    private void HandleTrackEnded(LavalinkTrackEndEvent trackEnd)
    {
        lock (_trackEndLock)
        {
            var wait = _trackEndWait;
            if (wait is null || wait.GuildId != trackEnd.GuildId)
            {
                return;
            }

            // Сверяем идентификатор (URL фразы): событие прошлого трека,
            // пришедшее с задержкой, иначе завершило бы ожидание следующей
            // фразы. encoded для этого не годится: узел перекодирует трек при
            // воспроизведении, и в событии он отличается от выданного loadtracks.
            if (
                !string.IsNullOrEmpty(wait.TrackIdentifier)
                && !string.IsNullOrEmpty(trackEnd.Identifier)
                && !string.Equals(
                    wait.TrackIdentifier,
                    trackEnd.Identifier,
                    StringComparison.Ordinal
                )
            )
            {
                return;
            }

            wait.Completion.TrySetResult();
        }
    }

    private static TimeSpan GetPlaybackDelay(int durationMs) =>
        TimeSpan.FromMilliseconds(Math.Max(0, durationMs) + PlaybackTailMilliseconds);

    private static TimeSpan GetTrackEndTimeout(int durationMs) =>
        TimeSpan.FromMilliseconds(Math.Max(0, durationMs) + TrackEndTimeoutMarginMilliseconds);

    private void Enqueue(PlaybackItem item)
    {
        lock (_queueLock)
        {
            while (_queuedPhrases >= MaxQueuedPhrases && _queue.Reader.TryRead(out var dropped))
            {
                _queuedPhrases--;
                logger.LogWarning(
                    "Discord TTS relay: очередь переполнена ({Limit}), старейшая фраза {PhraseId} отброшена",
                    MaxQueuedPhrases,
                    dropped.Id
                );
            }

            if (_queue.Writer.TryWrite(item))
            {
                _queuedPhrases++;
            }
            else
            {
                logger.LogWarning("Discord TTS relay: очередь закрыта, фрагмент отброшен");
            }
        }
    }

    private bool TryDequeue(out PlaybackItem item)
    {
        lock (_queueLock)
        {
            if (_queue.Reader.TryRead(out var dequeued))
            {
                _queuedPhrases--;
                item = dequeued;
                return true;
            }
        }

        item = null!;
        return false;
    }

    private int GetQueuedPhraseCount()
    {
        lock (_queueLock)
        {
            return _queuedPhrases;
        }
    }

    private void ClearQueue()
    {
        lock (_queueLock)
        {
            while (_queue.Reader.TryRead(out _)) { }

            _queuedPhrases = 0;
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
            catch (ObjectDisposedException)
            {
                // Плеер уже завершился и освободил CTS — отменять нечего.
            }
        }
    }

    internal void SetRouting(bool enabled, string? reason = null)
    {
        if (_isVoiceRoutingEnabled == enabled)
        {
            return;
        }

        _isVoiceRoutingEnabled = enabled;

        if (enabled)
        {
            _lastRelayError = null;
        }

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
                SubjectId = _configuration.CurrentValue.TtsRelayTargetVoiceChannelId.ToString(),
                Summary = summary,
                Metadata = reason is null
                    ? null
                    : new Dictionary<string, string?> { ["reason"] = reason },
            }
        );

    private sealed record PlaybackItem(string Id, string Url, int DurationMs);

    /// <summary>Ожидание окончания конкретного трека на плеере гильдии.</summary>
    private sealed record TrackEndWait(
        ulong GuildId,
        string TrackIdentifier,
        TaskCompletionSource Completion
    );
}
