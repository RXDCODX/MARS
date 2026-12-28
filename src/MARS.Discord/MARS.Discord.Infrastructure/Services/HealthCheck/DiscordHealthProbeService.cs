using DSharpPlus;
using DSharpPlus.EventArgs;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Observability;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Shared.Constants.Discord;
using MARS.Shared.Kernel.Observability;

namespace MARS.Discord.Infrastructure.Services.HealthCheck;

/// <summary>
/// Периодическая техническая проверка Discord: сообщение отправляется REST API
/// в техканал и должно вернуться событием gateway. Проверка сериализована,
/// запускается сразу после каждого подключения и далее раз в 10 минут.
/// </summary>
public sealed class DiscordHealthProbeService(
    IDiscordGatewayService gateway,
    IDiscordProbeRestClient restClient,
    IMarsGrpcClient grpcClient,
    TimeProvider timeProvider,
    IBusinessActivityLogger businessActivity,
    ILogger<DiscordHealthProbeService> logger
) : IDiscordHealthProbeService, IHostedService
{
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly Lock _statusLock = new();
    private readonly Lock _pendingLock = new();
    private readonly SemaphoreSlim _probeGate = new(1, 1);
    private readonly DiscordGatewaySignal _schedulerSignal = new();
    private DiscordHealthProbeStatusSnapshot _status = EmptyStatus();
    private PendingProbe? _pendingProbe;
    private volatile bool _settingLoaded;
    private long _settingsVersion;
    private bool _pendingImmediate;
    private bool _handlersRegistered;
    private CancellationTokenSource? _backgroundCancellation;
    private Task? _backgroundTask;

    internal TimeSpan ProbeInterval { get; set; } =
        TimeSpan.FromSeconds(DiscordHealthProbeConstants.IntervalSeconds);

    internal TimeSpan EchoTimeout { get; set; } =
        TimeSpan.FromSeconds(DiscordHealthProbeConstants.EchoTimeoutSeconds);

    internal TimeSpan ManualRunTimeout { get; set; } =
        TimeSpan.FromSeconds(DiscordHealthProbeConstants.ManualTimeoutSeconds);

    internal TimeSpan SettingRetryInitialDelay { get; set; } =
        TimeSpan.FromMilliseconds(DiscordHealthProbeConstants.SettingRetryInitialMilliseconds);

    internal TimeSpan SettingRetryMaxDelay { get; set; } =
        TimeSpan.FromSeconds(DiscordHealthProbeConstants.SettingRetryMaxSeconds);

    public DiscordHealthProbeStatusSnapshot GetStatus()
    {
        lock (_statusLock)
        {
            return _status;
        }
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_handlersRegistered)
        {
            gateway.RegisterMessageCreatedHandler(HandleMessageCreatedAsync);
            gateway.RegisterConnectionEstablishedHandler(HandleConnectionEstablishedAsync);
            _handlersRegistered = true;
        }

        if (_backgroundTask is null || _backgroundTask.IsCompleted)
        {
            var cancellation = new CancellationTokenSource();
            _backgroundCancellation = cancellation;
            _backgroundTask = Task.Run(() => RunSchedulerAsync(cancellation.Token));
        }

        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        var cancellation = _backgroundCancellation;
        var task = _backgroundTask;

        if (cancellation is not null)
        {
            try
            {
                await cancellation.CancelAsync();
            }
            catch (ObjectDisposedException)
            {
                // Повторная остановка уже освободила CTS.
            }
            _schedulerSignal.Signal();
        }

        if (task is not null)
        {
            try
            {
                await task.WaitAsync(
                    TimeSpan.FromSeconds(DiscordHealthProbeConstants.StopTimeoutSeconds),
                    cancellationToken
                );
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Хост остановлен: не ждём фоновую задачу дольше отмены хоста.
            }
            catch (TimeoutException)
            {
                logger.LogWarning("Фоновая проверка техканала Discord не остановилась вовремя");
            }
        }

        _backgroundTask = null;
        _backgroundCancellation = null;
        if (cancellation is not null)
        {
            cancellation.Dispose();
        }
    }

    public async Task<DiscordOperationResult> SetChannelAsync(
        ulong? channelId,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await grpcClient.SettingsHealth.SetDiscordHealthChannelAsync(
                channelId,
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "Не удалось сохранить настройку техканала проверки Discord: {Error}",
                DiscordLogSanitizer.Describe(exception)
            );
            return DiscordOperationResult.Bad(
                "Не удалось сохранить настройку техканала в MARS.Settings"
            );
        }

        var now = _timeProvider.GetUtcNow();
        lock (_statusLock)
        {
            _settingLoaded = true;
            _settingsVersion++;
            _pendingImmediate = false;
            _status = _status with
            {
                Configured = channelId.HasValue,
                ChannelId = channelId,
                State = channelId.HasValue
                    ? DiscordHealthProbeState.Idle
                    : DiscordHealthProbeState.Disabled,
                LastError = null,
                ConsecutiveFailures = 0,
                NextRunAtUtc = channelId.HasValue && gateway.IsConnected ? now : null,
            };
        }

        _schedulerSignal.Signal();
        return DiscordOperationResult.Ok("Настройка техканала сохранена");
    }

    public async Task<DiscordHealthProbeResult> RunManualAsync(
        CancellationToken cancellationToken = default
    )
    {
        var snapshot = GetStatus();
        if (!_settingLoaded || snapshot.ChannelId is null)
        {
            var error = snapshot.LastError ?? "Техканал проверки не настроен";
            return new DiscordHealthProbeResult(false, null, error, snapshot);
        }

        if (!gateway.IsConnected)
        {
            return new DiscordHealthProbeResult(
                false,
                null,
                "Discord gateway не подключён",
                snapshot
            );
        }

        var timeout = ManualRunTimeout;
        using var timeoutCts = new CancellationTokenSource(timeout, _timeProvider);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            timeoutCts.Token
        );
        var limit = new ManualProbeLimit(
            _timeProvider.GetUtcNow() + timeout,
            timeoutCts.Token,
            cancellationToken,
            $"Ручная проверка техканала не завершилась за {timeout.TotalSeconds:0.#} с"
        );

        try
        {
            return await ExecuteProbeAsync(linkedCts.Token, limit);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new DiscordHealthProbeResult(false, null, limit.TimeoutError, GetStatus());
        }
    }

    private async Task RunSchedulerAsync(CancellationToken cancellationToken)
    {
        var retryDelay = SettingRetryInitialDelay;
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var observedVersion = _schedulerSignal.Version;

                if (!_settingLoaded)
                {
                    if (await TryLoadSettingAsync(cancellationToken))
                    {
                        retryDelay = SettingRetryInitialDelay;
                        continue;
                    }

                    await _schedulerSignal.WaitAsync(
                        observedVersion,
                        retryDelay,
                        _timeProvider,
                        cancellationToken
                    );
                    retryDelay = NextRetryDelay(retryDelay);
                    continue;
                }

                var snapshot = GetStatus();
                if (snapshot.ChannelId is null)
                {
                    UpdateStatus(current =>
                        current with
                        {
                            Configured = false,
                            State = DiscordHealthProbeState.Disabled,
                            NextRunAtUtc = null,
                        }
                    );
                    await WaitUntilSignalledAsync(observedVersion, cancellationToken);
                    continue;
                }

                if (!gateway.IsConnected)
                {
                    UpdateStatus(current =>
                        current with
                        {
                            Configured = true,
                            State = DiscordHealthProbeState.Idle,
                            NextRunAtUtc = null,
                        }
                    );
                    await WaitUntilSignalledAsync(observedVersion, cancellationToken);
                    continue;
                }

                var now = _timeProvider.GetUtcNow();
                var nextRun = snapshot.NextRunAtUtc;
                if (nextRun is null)
                {
                    lock (_statusLock)
                    {
                        _status = _status with { NextRunAtUtc = now };
                    }
                    continue;
                }

                if (nextRun > now)
                {
                    await _schedulerSignal.WaitAsync(
                        observedVersion,
                        nextRun.Value - now,
                        _timeProvider,
                        cancellationToken
                    );
                    continue;
                }

                await ExecuteProbeAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Штатная остановка хоста.
        }
        catch (Exception exception)
        {
            logger.LogError(
                "Ошибка планировщика проверки техканала Discord: {Error}",
                DiscordLogSanitizer.Describe(exception)
            );
        }
    }

    private async Task<bool> TryLoadSettingAsync(CancellationToken cancellationToken)
    {
        try
        {
            var setting = await grpcClient.SettingsHealth.GetDiscordHealthChannelAsync(
                cancellationToken
            );
            var now = _timeProvider.GetUtcNow();
            var channelId = setting.Configured ? setting.ChannelId : null;
            lock (_statusLock)
            {
                _settingLoaded = true;
                _settingsVersion++;
                _pendingImmediate = false;
                _status = _status with
                {
                    Configured = channelId.HasValue,
                    ChannelId = channelId,
                    State = channelId.HasValue
                        ? DiscordHealthProbeState.Idle
                        : DiscordHealthProbeState.Disabled,
                    LastError = null,
                    NextRunAtUtc = channelId.HasValue && gateway.IsConnected ? now : null,
                };
            }

            _schedulerSignal.Signal();
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }
        catch (Exception exception)
        {
            UpdateStatus(current =>
                current with
                {
                    Configured = false,
                    ChannelId = null,
                    State = DiscordHealthProbeState.Disabled,
                    LastError = "Не удалось загрузить настройку техканала из MARS.Settings",
                    NextRunAtUtc = null,
                }
            );
            logger.LogWarning(
                "Не удалось загрузить настройку техканала Discord; повтор с backoff: {Error}",
                DiscordLogSanitizer.Describe(exception)
            );
            return false;
        }
    }

    private TimeSpan NextRetryDelay(TimeSpan current)
    {
        var doubled = TimeSpan.FromTicks(current.Ticks * 2);
        return doubled > SettingRetryMaxDelay ? SettingRetryMaxDelay : doubled;
    }

    private async Task WaitUntilSignalledAsync(
        long observedVersion,
        CancellationToken cancellationToken
    )
    {
        await _schedulerSignal.WaitAsync(
            observedVersion,
            Timeout.InfiniteTimeSpan,
            _timeProvider,
            cancellationToken
        );
    }

    private Task HandleConnectionEstablishedAsync()
    {
        var now = _timeProvider.GetUtcNow();
        lock (_statusLock)
        {
            _pendingImmediate = true;
            if (_status.ChannelId is not null)
            {
                _status = _status with
                {
                    Configured = true,
                    State = DiscordHealthProbeState.Idle,
                    NextRunAtUtc = now,
                };
            }
        }

        _schedulerSignal.Signal();
        return Task.CompletedTask;
    }

    private Task HandleMessageCreatedAsync(DiscordClient client, MessageCreatedEventArgs args)
    {
        var message = args?.Message;
        var author = args?.Author;
        var channel = args?.Channel;
        var botId = client?.CurrentUser?.Id;

        if (message is null || author is null || channel is null || botId is null)
        {
            return Task.CompletedTask;
        }

        ObserveMessage(channel.Id, author.Id, botId.Value, message.Id, message.Content);
        return Task.CompletedTask;
    }

    internal bool ObserveMessage(
        ulong channelId,
        ulong authorId,
        ulong botId,
        ulong messageId,
        string? content
    )
    {
        if (authorId != botId || string.IsNullOrEmpty(content))
        {
            return false;
        }

        PendingProbe? pending;
        lock (_pendingLock)
        {
            pending = _pendingProbe;
        }

        if (
            pending is null
            || pending.ChannelId != channelId
            || !content.Contains(pending.Nonce, StringComparison.Ordinal)
        )
        {
            return false;
        }

        // До возврата REST-ответа id ещё неизвестен: эхо принимается по nonce,
        // каналу и автору; когда id известен, он обязан совпасть.
        var knownMessageId = pending.MessageId;
        if (knownMessageId != 0 && knownMessageId != messageId)
        {
            return false;
        }

        pending.Completion.TrySetResult(new ProbeEcho(messageId, _timeProvider.GetUtcNow()));
        return true;
    }

    internal Task<DiscordHealthProbeResult> ExecuteProbeAsync(
        CancellationToken cancellationToken
    ) => ExecuteProbeAsync(cancellationToken, manualLimit: null);

    private async Task<DiscordHealthProbeResult> ExecuteProbeAsync(
        CancellationToken cancellationToken,
        ManualProbeLimit? manualLimit
    )
    {
        var enteredGate = false;
        if (manualLimit is not null)
        {
            if (manualLimit.Deadline <= _timeProvider.GetUtcNow())
            {
                return ManualTimeoutResult(manualLimit);
            }

            try
            {
                await _probeGate.WaitAsync(cancellationToken);
                enteredGate = true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                if (manualLimit.IsTimedOut)
                {
                    return ManualTimeoutResult(manualLimit);
                }

                throw;
            }

            if (_timeProvider.GetUtcNow() >= manualLimit.Deadline)
            {
                _probeGate.Release();
                return ManualTimeoutResult(manualLimit);
            }
        }
        else
        {
            await _probeGate.WaitAsync(cancellationToken);
            enteredGate = true;
        }

        var checkingStarted = false;
        var finalized = false;
        long settingsVersion = 0;
        DiscordHealthProbeStatusSnapshot previousStatus = EmptyStatus();

        try
        {
            DiscordHealthProbeStatusSnapshot initial;
            long observedSettingsVersion;
            lock (_statusLock)
            {
                initial = _status;
                observedSettingsVersion = _settingsVersion;
            }

            settingsVersion = observedSettingsVersion;

            if (initial.ChannelId is not { } channelId)
            {
                return new DiscordHealthProbeResult(
                    false,
                    null,
                    "Техканал проверки не настроен",
                    initial
                );
            }

            if (!gateway.IsConnected)
            {
                return new DiscordHealthProbeResult(
                    false,
                    null,
                    "Discord gateway не подключён",
                    initial
                );
            }

            var observedGeneration = gateway.ConnectionGeneration;
            var startedAt = _timeProvider.GetUtcNow();
            if (manualLimit is not null && manualLimit.IsTimedOut)
            {
                return ManualTimeoutResult(manualLimit);
            }

            lock (_statusLock)
            {
                if (_settingsVersion != observedSettingsVersion || _status.ChannelId != channelId)
                {
                    return new DiscordHealthProbeResult(
                        false,
                        null,
                        "Настройка техканала изменилась во время проверки",
                        _status
                    );
                }

                previousStatus = _status;
                _pendingImmediate = false;
                _status = _status with
                {
                    State = DiscordHealthProbeState.Checking,
                    LastRunAtUtc = startedAt,
                    LastError = null,
                };
                checkingStarted = true;
            }

            var nonce = Guid.NewGuid().ToString("N");
            var marker = $"MARS health check {nonce}";
            var pending = new PendingProbe(
                channelId,
                nonce,
                new TaskCompletionSource<ProbeEcho>(
                    TaskCreationOptions.RunContinuationsAsynchronously
                )
            );
            lock (_pendingLock)
            {
                _pendingProbe = pending;
            }

            DiscordProbeSendResult sendResult;
            try
            {
                var sendTask = restClient.SendMessageAsync(channelId, marker, cancellationToken);
                if (manualLimit is null)
                {
                    sendResult = await sendTask;
                }
                else
                {
                    var remaining = manualLimit.Deadline - _timeProvider.GetUtcNow();
                    if (remaining <= TimeSpan.Zero)
                    {
                        ClearPending(pending);
                        finalized = true;
                        return FailManualTimeout(manualLimit, settingsVersion);
                    }

                    sendResult = await sendTask.WaitAsync(
                        remaining,
                        _timeProvider,
                        cancellationToken
                    );
                }
            }
            catch (TimeoutException) when (manualLimit is not null)
            {
                ClearPending(pending);
                finalized = true;
                return FailManualTimeout(manualLimit, settingsVersion);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                ClearPending(pending);
                finalized = true;
                if (manualLimit?.IsTimedOut == true)
                {
                    return FailManualTimeout(manualLimit, settingsVersion);
                }

                RestoreCancelled(settingsVersion, previousStatus);
                throw;
            }
            catch (Exception exception)
            {
                ClearPending(pending);
                logger.LogWarning(
                    "Ошибка REST-отправки проверочного сообщения Discord: {Error}",
                    DiscordLogSanitizer.Describe(exception)
                );
                sendResult = DiscordProbeSendResult.Fail(
                    DiscordRestErrorKind.Unknown,
                    "Ошибка отправки проверочного сообщения в Discord"
                );
            }

            if (!sendResult.Success)
            {
                ClearPending(pending);
                finalized = true;
                return HandleSendFailure(
                    settingsVersion,
                    observedGeneration,
                    sendResult.ErrorKind,
                    sendResult.Error ?? "Не удалось отправить проверочное сообщение"
                );
            }

            pending.SetMessageId(sendResult.MessageId);

            var success = false;
            int? latencyMs = null;
            string? failureError = null;
            ManualProbeLimit? manualTimeout = null;

            try
            {
                var echo = await pending.Completion.Task.WaitAsync(
                    EchoTimeout,
                    _timeProvider,
                    cancellationToken
                );
                var receivedAt = echo.ReceivedAtUtc;
                latencyMs = Math.Max(
                    0,
                    (int)Math.Round((receivedAt - startedAt).TotalMilliseconds)
                );
                success = true;
            }
            catch (TimeoutException)
            {
                failureError =
                    $"Проверочное сообщение не вернулось через gateway за {EchoTimeout.TotalSeconds:0.#} с";
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                if (manualLimit?.IsTimedOut == true)
                {
                    manualTimeout = manualLimit;
                }
                else
                {
                    finalized = true;
                    RestoreCancelled(settingsVersion, previousStatus);
                    throw;
                }
            }
            finally
            {
                ClearPending(pending);
            }

            if (manualTimeout is not null)
            {
                finalized = true;
                return FailManualTimeout(manualTimeout, settingsVersion);
            }

            if (success)
            {
                var completedAt = _timeProvider.GetUtcNow();
                var applied = TryUpdateStatus(
                    settingsVersion,
                    current =>
                    {
                        var next = _pendingImmediate ? completedAt : completedAt + ProbeInterval;
                        return current with
                        {
                            State = DiscordHealthProbeState.Succeeded,
                            LastSuccessAtUtc = completedAt,
                            LastLatencyMs = latencyMs,
                            NextRunAtUtc = next,
                            ConsecutiveFailures = 0,
                            LastError = null,
                        };
                    }
                );
                finalized = true;

                if (!applied)
                {
                    await DeleteProbeMessageSafeAsync(
                        channelId,
                        sendResult.MessageId,
                        cancellationToken
                    );
                    return new DiscordHealthProbeResult(
                        false,
                        null,
                        "Настройка техканала изменилась во время проверки",
                        GetStatus()
                    );
                }

                gateway.NotifyHealthProbeSucceeded(observedGeneration);
                logger.LogInformation(
                    "Проверка техканала Discord пройдена: RTT {LatencyMs} мс",
                    latencyMs
                );
                await DeleteProbeMessageSafeAsync(
                    channelId,
                    sendResult.MessageId,
                    cancellationToken
                );
                _schedulerSignal.Signal();
                return new DiscordHealthProbeResult(true, latencyMs, null, GetStatus());
            }

            var failedAt = _timeProvider.GetUtcNow();
            var error = failureError ?? "Проверочное сообщение не вернулось через gateway";
            var failureApplied = TryUpdateFailure(
                settingsVersion,
                failedAt,
                DiscordHealthProbeState.Failed,
                error
            );
            finalized = true;
            if (failureApplied)
            {
                logger.LogWarning("Проверка техканала Discord не пройдена: {Error}", error);
                LogFailureActivity("probe-timeout", error);
                gateway.NotifyHealthProbeFailed(observedGeneration, error);
            }

            await DeleteProbeMessageSafeAsync(channelId, sendResult.MessageId, cancellationToken);
            _schedulerSignal.Signal();
            return failureApplied
                ? new DiscordHealthProbeResult(false, null, error, GetStatus())
                : new DiscordHealthProbeResult(
                    false,
                    null,
                    "Настройка техканала изменилась во время проверки",
                    GetStatus()
                );
        }
        finally
        {
            if (checkingStarted && !finalized)
            {
                RestoreInterrupted(settingsVersion, previousStatus);
            }

            if (enteredGate)
            {
                _probeGate.Release();
            }
        }
    }

    private DiscordHealthProbeResult ManualTimeoutResult(ManualProbeLimit limit) =>
        new(false, null, limit.TimeoutError, GetStatus());

    private DiscordHealthProbeResult FailManualTimeout(
        ManualProbeLimit limit,
        long expectedSettingsVersion
    )
    {
        var failedAt = _timeProvider.GetUtcNow();
        if (
            TryUpdateFailure(
                expectedSettingsVersion,
                failedAt,
                DiscordHealthProbeState.Failed,
                limit.TimeoutError
            )
        )
        {
            logger.LogWarning(
                "Ручная проверка техканала Discord не завершилась вовремя: {Error}",
                limit.TimeoutError
            );
            LogFailureActivity("probe-timeout", limit.TimeoutError);
        }

        _schedulerSignal.Signal();
        return new DiscordHealthProbeResult(false, null, limit.TimeoutError, GetStatus());
    }

    private void RestoreCancelled(
        long expectedSettingsVersion,
        DiscordHealthProbeStatusSnapshot previousStatus
    )
    {
        var now = _timeProvider.GetUtcNow();
        TryUpdateStatus(
            expectedSettingsVersion,
            current =>
                current with
                {
                    State = current.Configured
                        ? DiscordHealthProbeState.Idle
                        : DiscordHealthProbeState.Disabled,
                    LastError = "Проверка техканала отменена",
                    NextRunAtUtc = previousStatus.NextRunAtUtc ?? (current.Configured ? now : null),
                }
        );
    }

    private void RestoreInterrupted(
        long expectedSettingsVersion,
        DiscordHealthProbeStatusSnapshot previousStatus
    )
    {
        var now = _timeProvider.GetUtcNow();
        TryUpdateStatus(
            expectedSettingsVersion,
            current =>
                current with
                {
                    State = current.Configured
                        ? DiscordHealthProbeState.Idle
                        : DiscordHealthProbeState.Disabled,
                    LastError = "Проверка техканала прервана",
                    NextRunAtUtc = previousStatus.NextRunAtUtc ?? (current.Configured ? now : null),
                }
        );
    }

    private DiscordHealthProbeResult HandleSendFailure(
        long expectedSettingsVersion,
        long observedGeneration,
        DiscordRestErrorKind errorKind,
        string error
    )
    {
        var now = _timeProvider.GetUtcNow();
        var state =
            errorKind == DiscordRestErrorKind.ChannelAccessDenied
                ? DiscordHealthProbeState.ConfigError
                : DiscordHealthProbeState.Failed;
        var applied = TryUpdateFailure(expectedSettingsVersion, now, state, error);
        if (applied)
        {
            switch (errorKind)
            {
                case DiscordRestErrorKind.Unauthorized:
                    logger.LogWarning("Проверка техканала Discord: {Error}", error);
                    LogFailureActivity("probe-unauthorized", error);
                    gateway.NotifyHealthProbeUnauthorized(observedGeneration, error);
                    break;

                case DiscordRestErrorKind.ChannelAccessDenied:
                    logger.LogWarning(
                        "Проверка техканала Discord: ошибка конфигурации: {Error}",
                        error
                    );
                    LogFailureActivity("probe-config-error", error);
                    break;

                default:
                    logger.LogWarning(
                        "Проверка техканала Discord не удалась (сеть/сервер): {Error}",
                        error
                    );
                    LogFailureActivity("probe-network-error", error);
                    break;
            }
        }

        _schedulerSignal.Signal();
        return applied
            ? new DiscordHealthProbeResult(false, null, error, GetStatus())
            : new DiscordHealthProbeResult(
                false,
                null,
                "Настройка техканала изменилась во время проверки",
                GetStatus()
            );
    }

    private bool TryUpdateFailure(
        long expectedSettingsVersion,
        DateTimeOffset failedAt,
        DiscordHealthProbeState state,
        string error
    ) =>
        TryUpdateStatus(
            expectedSettingsVersion,
            current =>
            {
                var next = _pendingImmediate ? failedAt : failedAt + ProbeInterval;
                return current with
                {
                    State = state,
                    LastError = error,
                    NextRunAtUtc = next,
                    ConsecutiveFailures = current.ConsecutiveFailures + 1,
                };
            }
        );

    private bool TryUpdateStatus(
        long expectedSettingsVersion,
        Func<DiscordHealthProbeStatusSnapshot, DiscordHealthProbeStatusSnapshot> update
    )
    {
        lock (_statusLock)
        {
            if (_settingsVersion != expectedSettingsVersion)
            {
                return false;
            }

            _status = update(_status);
            return true;
        }
    }

    private void LogFailureActivity(string action, string error)
    {
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "discord-health",
                Action = action,
                Outcome = BusinessActivityOutcome.Failed,
                Level = BusinessActivityLevel.Error,
                ActorType = "service",
                ActorDisplayName = "MARS.Discord",
                Platform = "Discord",
                SubjectType = "health-check",
                Summary = "проверка техканала Discord не пройдена",
                Metadata = new Dictionary<string, string?> { ["error"] = error },
            }
        );
    }

    private async Task DeleteProbeMessageSafeAsync(
        ulong channelId,
        ulong messageId,
        CancellationToken cancellationToken
    )
    {
        if (messageId == 0)
        {
            return;
        }

        try
        {
            var result = await restClient.DeleteMessageAsync(
                channelId,
                messageId,
                cancellationToken
            );
            if (!result.Success)
            {
                logger.LogWarning(
                    "Не удалось удалить проверочное сообщение Discord {MessageId}: {Error}",
                    messageId,
                    result.Error
                );
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Остановка хоста: сообщение останется, но пробу это не отменяет.
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "Не удалось удалить проверочное сообщение Discord {MessageId}: {Error}",
                messageId,
                DiscordLogSanitizer.Describe(exception)
            );
        }
    }

    private void ClearPending(PendingProbe pending)
    {
        lock (_pendingLock)
        {
            if (ReferenceEquals(_pendingProbe, pending))
            {
                _pendingProbe = null;
            }
        }
    }

    private void UpdateStatus(
        Func<DiscordHealthProbeStatusSnapshot, DiscordHealthProbeStatusSnapshot> update
    )
    {
        lock (_statusLock)
        {
            _status = update(_status);
        }
    }

    private static DiscordHealthProbeStatusSnapshot EmptyStatus() =>
        new(
            Configured: false,
            ChannelId: null,
            State: DiscordHealthProbeState.Disabled,
            LastRunAtUtc: null,
            LastSuccessAtUtc: null,
            LastLatencyMs: null,
            NextRunAtUtc: null,
            ConsecutiveFailures: 0,
            LastError: null
        );

    private sealed class PendingProbe(
        ulong channelId,
        string nonce,
        TaskCompletionSource<ProbeEcho> completion
    )
    {
        private long _messageId;

        public ulong ChannelId { get; } = channelId;

        public string Nonce { get; } = nonce;

        public TaskCompletionSource<ProbeEcho> Completion { get; } = completion;

        public ulong MessageId => (ulong)Interlocked.Read(ref _messageId);

        public void SetMessageId(ulong messageId) =>
            Interlocked.Exchange(ref _messageId, unchecked((long)messageId));
    }

    private sealed record ManualProbeLimit(
        DateTimeOffset Deadline,
        CancellationToken TimeoutToken,
        CancellationToken CallerToken,
        string TimeoutError
    )
    {
        public bool IsTimedOut =>
            TimeoutToken.IsCancellationRequested && !CallerToken.IsCancellationRequested;
    }

    internal sealed record ProbeEcho(ulong MessageId, DateTimeOffset ReceivedAtUtc);
}
