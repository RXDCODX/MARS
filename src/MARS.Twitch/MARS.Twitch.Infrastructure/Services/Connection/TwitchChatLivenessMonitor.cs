using System.Globalization;
using System.Text;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Application.Configuration;
using Microsoft.Extensions.Options;
using TwitchLib.Client.Enums;
using TwitchLib.Client.Events;
using TwitchLib.Client.Interfaces;

namespace MARS.Twitch.Infrastructure.Services.Connection;

/// <summary>
/// Сторож живости чата Twitch: пассивно следит за серверными PING и
/// периодически отправляет техническую проверку в канал бота. При зависании
/// соединения (сокет «подключён», но трафик не идёт) принудительно пересоздаёт
/// транспорт через <see cref="ITwitchChatRecovery"/>.
/// </summary>
public sealed class TwitchChatLivenessMonitor : BackgroundService
{
    private static readonly TimeSpan DefaultProbeInterval = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan DefaultProbeTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DefaultPingTimeout = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan LoopInterval = TimeSpan.FromSeconds(1);
    private const string ProbeMessagePrefix = "[MARS] probe ";
    private const string PingTimeoutReason = "ping-timeout";
    private const string ProbeTimeoutReason = "probe-timeout";
    private const int MaxErrorLength = 200;

    private readonly ITwitchClient _client;
    private readonly ITwitchChatRecovery _recovery;
    private readonly ITwitchConnectionState _connectionState;
    private readonly IOptionsMonitor<TwitchConfiguration> _options;
    private readonly TimeProvider _timeProvider;
    private readonly ITwitchChatLivenessState _livenessState;
    private readonly IBusinessActivityLogger _businessActivity;
    private readonly ILogger<TwitchChatLivenessMonitor> _logger;

    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _wake = new(0, 1);
    private readonly HashSet<string> _readyChannels = new(StringComparer.OrdinalIgnoreCase);

    private bool _subscribed;
    private bool _connected;
    private DateTimeOffset? _watchdogBaseAtUtc;
    private DateTimeOffset? _nextProbeAtUtc;
    private bool _probeAwaitingReadiness;
    private bool _probeAwaitingAck;
    private DateTimeOffset _probeAttemptStartedAtUtc;
    private DateTimeOffset _probeSentAtUtc;
    private string? _pendingProbeChannel;
    private bool _recoveryInProgress;

    public TwitchChatLivenessMonitor(
        ITwitchClient client,
        ITwitchChatRecovery recovery,
        ITwitchConnectionState connectionState,
        IOptionsMonitor<TwitchConfiguration> options,
        TimeProvider timeProvider,
        ITwitchChatLivenessState livenessState,
        IBusinessActivityLogger businessActivity,
        ILogger<TwitchChatLivenessMonitor> logger
    )
    {
        _client = client;
        _recovery = recovery;
        _connectionState = connectionState;
        _options = options;
        _timeProvider = timeProvider;
        _livenessState = livenessState;
        _businessActivity = businessActivity;
        _logger = logger;
        Subscribe();
    }

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        Subscribe();
        await base.StartAsync(cancellationToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        try
        {
            await base.StopAsync(cancellationToken);
        }
        finally
        {
            Unsubscribe();
            ClearPendingState();
        }
    }

    public override void Dispose()
    {
        Unsubscribe();
        _wake.Dispose();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await TickAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Ошибка цикла мониторинга живости чата Twitch");
                }

                await WaitForWakeOrDelayAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    internal static string BuildProbeMessage(DateTimeOffset timestamp) =>
        ProbeMessagePrefix
        + timestamp.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    internal static string ResolveProbeChannel(string? configured)
    {
        var value = string.IsNullOrWhiteSpace(configured) ? TwitchConstants.BotName : configured;
        return NormalizeChannel(value) ?? TwitchConstants.BotName;
    }

    internal static TimeSpan ResolveProbeInterval(TwitchConfiguration configuration) =>
        ResolvePositive(configuration.ChatProbeInterval, DefaultProbeInterval);

    internal static TimeSpan ResolveProbeTimeout(TwitchConfiguration configuration) =>
        ResolvePositive(configuration.ChatProbeTimeout, DefaultProbeTimeout);

    internal static TimeSpan ResolvePingTimeout(TwitchConfiguration configuration) =>
        ResolvePositive(configuration.ChatPingTimeout, DefaultPingTimeout);

    internal void HandleConnected()
    {
        var now = _timeProvider.GetUtcNow();
        lock (_gate)
        {
            _connected = true;
            _watchdogBaseAtUtc = now;
            _readyChannels.Clear();
            _probeAwaitingReadiness = false;
            _probeAwaitingAck = false;
            _probeSentAtUtc = default;
            _pendingProbeChannel = null;
            _nextProbeAtUtc = now;
        }

        SignalWake();
    }

    internal void HandleDisconnected()
    {
        lock (_gate)
        {
            _connected = false;
            _watchdogBaseAtUtc = null;
            _nextProbeAtUtc = null;
            _readyChannels.Clear();
            _probeAwaitingReadiness = false;
            _probeAwaitingAck = false;
            _pendingProbeChannel = null;
        }
    }

    internal void ProcessRawLine(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        if (!TryParseLine(line, out var command, out var channelParam, out var trailing))
        {
            return;
        }

        var now = _timeProvider.GetUtcNow();

        if (string.Equals(command, "PING", StringComparison.OrdinalIgnoreCase))
        {
            lock (_gate)
            {
                if (_connected)
                {
                    _watchdogBaseAtUtc = now;
                }
            }

            _livenessState.RecordPing(now);
            return;
        }

        if (string.Equals(command, "USERSTATE", StringComparison.OrdinalIgnoreCase))
        {
            ProcessUserState(now, channelParam);
            return;
        }

        if (string.Equals(command, "NOTICE", StringComparison.OrdinalIgnoreCase))
        {
            ProcessNotice(now, line, trailing);
        }
    }

    internal async Task TickAsync(CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetUtcNow();
        var configuration = _options.CurrentValue;
        var pingTimeout = ResolvePingTimeout(configuration);
        var probeTimeout = ResolveProbeTimeout(configuration);
        var probeInterval = ResolveProbeInterval(configuration);
        var probeChannel = ResolveProbeChannel(configuration.ChatProbeChannel);
        var botActive = IsBotChatActive();

        var pingTimedOut = false;
        lock (_gate)
        {
            if (
                _connected
                && !_recoveryInProgress
                && _watchdogBaseAtUtc is { } watchdogBase
                && now - watchdogBase > pingTimeout
            )
            {
                pingTimedOut = true;
                _recoveryInProgress = true;
                _watchdogBaseAtUtc = now;
                _readyChannels.Clear();
                _probeAwaitingReadiness = false;
                _probeAwaitingAck = false;
                _pendingProbeChannel = null;
                _nextProbeAtUtc = null;
            }
        }

        if (pingTimedOut)
        {
            _logger.LogWarning(
                "Twitch chat PING watchdog timeout after {Timeout} without server PING; forcing reconnect",
                pingTimeout
            );
            LogBusinessActivity(
                "ping-timeout",
                "PING watchdog: нет PING от Twitch дольше допустимого"
            );
            await TriggerRecoveryAsync(PingTimeoutReason, cancellationToken);
            return;
        }

        if (!botActive)
        {
            return;
        }

        var ackTimedOut = false;
        var readinessTimedOut = false;
        var startAttempt = false;
        var sendProbe = false;
        var channelReady = false;

        lock (_gate)
        {
            if (!_connected || _recoveryInProgress)
            {
                return;
            }

            if (_probeAwaitingAck)
            {
                if (now - _probeSentAtUtc >= probeTimeout)
                {
                    ackTimedOut = true;
                    _recoveryInProgress = true;
                    _watchdogBaseAtUtc = now;
                    _probeAwaitingAck = false;
                    _probeSentAtUtc = default;
                    _pendingProbeChannel = null;
                    _nextProbeAtUtc = null;
                }
            }
            else if (_probeAwaitingReadiness)
            {
                if (now - _probeAttemptStartedAtUtc >= probeTimeout)
                {
                    readinessTimedOut = true;
                    _recoveryInProgress = true;
                    _watchdogBaseAtUtc = now;
                    _probeAwaitingReadiness = false;
                    _pendingProbeChannel = null;
                    _nextProbeAtUtc = null;
                }
                else if (
                    _pendingProbeChannel is { } pendingChannel
                    && _readyChannels.Contains(pendingChannel)
                )
                {
                    sendProbe = true;
                }
            }
            else if (_nextProbeAtUtc is { } dueAt && now >= dueAt)
            {
                startAttempt = true;
                channelReady = _readyChannels.Contains(probeChannel);
                _probeAwaitingReadiness = true;
                _probeAttemptStartedAtUtc = now;
                _pendingProbeChannel = probeChannel;
                _nextProbeAtUtc = null;
            }
        }

        if (ackTimedOut)
        {
            RecordProbeFailure(now, "timeout");
            await TriggerRecoveryAsync(ProbeTimeoutReason, cancellationToken);
            return;
        }

        if (readinessTimedOut)
        {
            RecordProbeFailure(now, "timeout");
            await TriggerRecoveryAsync(ProbeTimeoutReason, cancellationToken);
            return;
        }

        if (startAttempt)
        {
            if (channelReady)
            {
                sendProbe = true;
            }
            else
            {
                await EnsureProbeChannelJoinedAsync(probeChannel, cancellationToken);
                lock (_gate)
                {
                    if (
                        _connected
                        && !_recoveryInProgress
                        && _probeAwaitingReadiness
                        && _pendingProbeChannel is { } pendingChannel
                        && _readyChannels.Contains(pendingChannel)
                    )
                    {
                        sendProbe = true;
                    }
                }
            }
        }

        if (sendProbe)
        {
            await SendProbeAsync(probeChannel, probeInterval, cancellationToken);
        }
    }

    private bool IsBotChatActive() =>
        !_connectionState.IsChatFallback
        && string.Equals(
            _connectionState.ActiveChatAccount,
            "bot",
            StringComparison.OrdinalIgnoreCase
        );

    private void ProcessUserState(DateTimeOffset now, string? channelParam)
    {
        var channel = NormalizeChannel(channelParam);
        if (string.IsNullOrEmpty(channel))
        {
            return;
        }

        var succeeded = false;
        var sentAt = default(DateTimeOffset);
        var nextProbeInterval = ResolveProbeInterval(_options.CurrentValue);

        lock (_gate)
        {
            if (!_connected)
            {
                return;
            }

            if (_readyChannels.Add(channel))
            {
                // Первый USERSTATE после входа в канал — подтверждение готовности
                // канала, а не ответ на нашу проверку.
            }
            else if (
                _probeAwaitingAck
                && string.Equals(_pendingProbeChannel, channel, StringComparison.OrdinalIgnoreCase)
            )
            {
                _probeAwaitingAck = false;
                _probeAwaitingReadiness = false;
                sentAt = _probeSentAtUtc;
                _probeSentAtUtc = default;
                _pendingProbeChannel = null;
                _nextProbeAtUtc = now + nextProbeInterval;
                succeeded = true;
            }
        }

        if (!succeeded)
        {
            SignalWake();
            return;
        }

        var latencyMs = (int)Math.Max(0, (now - sentAt).TotalMilliseconds);
        _livenessState.RecordProbe(now, succeeded: true, error: null, latencyMs: latencyMs);
        _logger.LogDebug("Активная проверка чата Twitch подтверждена за {LatencyMs} мс", latencyMs);
        SignalWake();
    }

    private void ProcessNotice(DateTimeOffset now, string rawLine, string? trailing)
    {
        string? error = null;
        var interval = ResolveProbeInterval(_options.CurrentValue);

        lock (_gate)
        {
            if (!_connected || !_probeAwaitingAck)
            {
                return;
            }

            _probeAwaitingAck = false;
            _probeAwaitingReadiness = false;
            _probeSentAtUtc = default;
            _pendingProbeChannel = null;
            _nextProbeAtUtc = now + interval;
        }

        error = SanitizeNoticeError(rawLine, trailing);
        _livenessState.RecordProbe(now, succeeded: false, error: error, latencyMs: null);
        _logger.LogWarning(
            "Активная проверка чата Twitch получила NOTICE (соединение живо, переподключение не требуется): {Error}",
            error
        );
        LogBusinessActivity("probe-failed", "проверка чата Twitch получила NOTICE: " + error);
        SignalWake();
    }

    private async Task EnsureProbeChannelJoinedAsync(
        string channel,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var joined = _client.JoinedChannels;
            if (
                joined is not null
                && joined.Any(item =>
                    string.Equals(
                        NormalizeChannel(item.Channel),
                        channel,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
            )
            {
                return;
            }

            await _client.JoinChannelAsync(channel);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Не удалось войти в канал проверки Twitch {Channel}",
                channel
            );
        }
    }

    private async Task SendProbeAsync(
        string channel,
        TimeSpan probeInterval,
        CancellationToken cancellationToken
    )
    {
        var now = _timeProvider.GetUtcNow();
        var message = BuildProbeMessage(now);
        string activeChannel;

        lock (_gate)
        {
            if (!_connected || _recoveryInProgress || !_probeAwaitingReadiness)
            {
                return;
            }

            activeChannel = _pendingProbeChannel ?? channel;
            _probeAwaitingReadiness = false;
            _probeAwaitingAck = true;
            _probeSentAtUtc = now;
            _pendingProbeChannel = activeChannel;
        }

        try
        {
            await _client.SendMessageAsync(activeChannel, message);
            _logger.LogDebug(
                "Активная проверка чата Twitch отправлена в {Channel}: {Message}",
                activeChannel,
                message
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            ClearPendingProbe();
            throw;
        }
        catch (Exception exception)
        {
            ClearPendingProbe(probeInterval);
            var error = SanitizeText(exception.Message, "send-failed");
            _livenessState.RecordProbe(now, succeeded: false, error: error, latencyMs: null);
            _logger.LogWarning(
                exception,
                "Не удалось отправить активную проверку чата Twitch в {Channel}",
                activeChannel
            );
            LogBusinessActivity("probe-failed", "не удалось отправить проверку чата Twitch");
            await TriggerRecoveryAsync("probe-send-failed", cancellationToken);
        }
    }

    private void RecordProbeFailure(DateTimeOffset now, string error)
    {
        _livenessState.RecordProbe(now, succeeded: false, error: error, latencyMs: null);
        _logger.LogWarning("Активная проверка чата Twitch не подтверждена: {Error}", error);
        LogBusinessActivity("probe-failed", "проверка чата Twitch не подтверждена: " + error);
    }

    private async Task TriggerRecoveryAsync(string reason, CancellationToken cancellationToken)
    {
        _logger.LogWarning(
            "Принудительное восстановление подключения чата Twitch: {Reason}",
            reason
        );
        LogBusinessActivity(
            "recovery-triggered",
            "запущено принудительное переподключение чата Twitch: " + reason
        );

        try
        {
            var recovered = await _recovery.ForceReconnectAsync(reason, cancellationToken);
            LogRecoveryOutcome(reason, recovered, exception: null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation(
                "Принудительное восстановление подключения чата Twitch отменено: {Reason}",
                reason
            );
        }
        catch (Exception exception)
        {
            LogRecoveryOutcome(reason, recovered: false, exception);
        }
        finally
        {
            lock (_gate)
            {
                _recoveryInProgress = false;
            }
        }
    }

    private void LogRecoveryOutcome(string reason, bool recovered, Exception? exception)
    {
        if (exception is not null)
        {
            _logger.LogError(
                exception,
                "Ошибка принудительного восстановления подключения чата Twitch: {Reason}",
                reason
            );
            return;
        }

        if (!recovered)
        {
            _logger.LogError(
                "Принудительное восстановление подключения чата Twitch не подтвердило соединение: {Reason}",
                reason
            );
        }
    }

    private void LogBusinessActivity(string action, string summary)
    {
        try
        {
            _businessActivity.Log(
                new BusinessActivity
                {
                    Category = "twitch-chat",
                    Action = action,
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "system",
                    ActorDisplayName = "MARS.Twitch",
                    Platform = "Twitch",
                    SubjectType = "twitch-chat",
                    Summary = summary,
                    Level = BusinessActivityLevel.Warning,
                }
            );
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "Не удалось записать бизнес-активность чата Twitch");
        }
    }

    private void ClearPendingProbe(TimeSpan? nextInterval = null)
    {
        lock (_gate)
        {
            _probeAwaitingAck = false;
            _probeAwaitingReadiness = false;
            _probeSentAtUtc = default;
            _pendingProbeChannel = null;
            if (nextInterval is { } interval)
            {
                _nextProbeAtUtc = _timeProvider.GetUtcNow() + interval;
            }
        }
    }

    private void ClearPendingState()
    {
        lock (_gate)
        {
            _connected = false;
            _watchdogBaseAtUtc = null;
            _nextProbeAtUtc = null;
            _readyChannels.Clear();
            _probeAwaitingReadiness = false;
            _probeAwaitingAck = false;
            _probeSentAtUtc = default;
            _pendingProbeChannel = null;
        }
    }

    private void Subscribe()
    {
        if (_subscribed)
        {
            return;
        }

        _client.OnConnected += OnConnectedAsync;
        _client.OnDisconnected += OnDisconnectedAsync;
        _client.OnConnectionError += OnConnectionErrorAsync;
        _client.OnIncorrectLogin += OnIncorrectLoginAsync;
        _client.OnSendReceiveData += OnSendReceiveDataAsync;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_subscribed)
        {
            return;
        }

        _subscribed = false;
        try
        {
            _client.OnConnected -= OnConnectedAsync;
            _client.OnDisconnected -= OnDisconnectedAsync;
            _client.OnConnectionError -= OnConnectionErrorAsync;
            _client.OnIncorrectLogin -= OnIncorrectLoginAsync;
            _client.OnSendReceiveData -= OnSendReceiveDataAsync;
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "Не удалось отписаться от событий TwitchClient");
        }
    }

    private Task OnConnectedAsync(object? sender, OnConnectedEventArgs args)
    {
        try
        {
            HandleConnected();
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "Ошибка обработки подключения Twitch");
        }

        return Task.CompletedTask;
    }

    private Task OnDisconnectedAsync(object? sender, OnDisconnectedArgs args)
    {
        try
        {
            HandleDisconnected();
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "Ошибка обработки отключения Twitch");
        }

        return Task.CompletedTask;
    }

    private Task OnConnectionErrorAsync(object? sender, OnConnectionErrorArgs args)
    {
        try
        {
            HandleDisconnected();
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "Ошибка обработки ошибки подключения Twitch");
        }

        return Task.CompletedTask;
    }

    private Task OnIncorrectLoginAsync(object? sender, OnIncorrectLoginArgs args)
    {
        try
        {
            HandleDisconnected();
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "Ошибка обработки отказа входа Twitch");
        }

        return Task.CompletedTask;
    }

    private Task OnSendReceiveDataAsync(object? sender, OnSendReceiveDataArgs args)
    {
        try
        {
            if (args.Direction == SendReceiveDirection.Received)
            {
                ProcessRawLine(args.Data);
            }
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "Ошибка обработки строки IRC Twitch");
        }

        return Task.CompletedTask;
    }

    private async Task WaitForWakeOrDelayAsync(CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var delayTask = Task.Delay(LoopInterval, _timeProvider, linked.Token);
        var wakeTask = _wake.WaitAsync(linked.Token);

        try
        {
            await Task.WhenAny(delayTask, wakeTask);
            await linked.CancelAsync();
            try
            {
                await delayTask;
            }
            catch (OperationCanceledException)
            {
                // The delay was replaced by a wake signal or shutdown.
            }

            try
            {
                await wakeTask;
            }
            catch (OperationCanceledException)
            {
                // The wake or delay wait was cancelled.
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
    }

    private void SignalWake()
    {
        try
        {
            if (_wake.CurrentCount == 0)
            {
                _wake.Release();
            }
        }
        catch (SemaphoreFullException)
        {
            // A wake-up is already pending.
        }
        catch (ObjectDisposedException)
        {
            // Monitor is already disposed.
        }
    }

    internal static bool TryParseLine(
        string line,
        out string command,
        out string? channel,
        out string? trailing
    )
    {
        command = string.Empty;
        channel = null;
        trailing = null;

        var span = line.AsSpan().Trim();
        if (span.IsEmpty)
        {
            return false;
        }

        if (span[0] == '@')
        {
            var tagsEnd = span.IndexOf(' ');
            if (tagsEnd < 0)
            {
                return false;
            }

            span = span[(tagsEnd + 1)..].TrimStart();
        }

        if (span.IsEmpty)
        {
            return false;
        }

        if (span[0] == ':')
        {
            var prefixEnd = span.IndexOf(' ');
            if (prefixEnd < 0)
            {
                return false;
            }

            span = span[(prefixEnd + 1)..].TrimStart();
        }

        if (span.IsEmpty)
        {
            return false;
        }

        var commandEnd = span.IndexOf(' ');
        ReadOnlySpan<char> commandSpan;
        ReadOnlySpan<char> rest;
        if (commandEnd < 0)
        {
            commandSpan = span;
            rest = ReadOnlySpan<char>.Empty;
        }
        else
        {
            commandSpan = span[..commandEnd];
            rest = span[(commandEnd + 1)..].TrimStart();
        }

        if (commandSpan.IsEmpty)
        {
            return false;
        }

        command = commandSpan.ToString();
        if (rest.IsEmpty)
        {
            return true;
        }

        if (rest[0] == ':')
        {
            trailing = rest[1..].ToString();
            return true;
        }

        var paramEnd = rest.IndexOf(' ');
        if (paramEnd < 0)
        {
            channel = rest.ToString();
            return true;
        }

        channel = rest[..paramEnd].ToString();
        var afterParam = rest[(paramEnd + 1)..].TrimStart();
        if (afterParam.IsEmpty)
        {
            return true;
        }

        if (afterParam[0] == ':')
        {
            trailing = afterParam[1..].ToString();
        }
        else
        {
            var trailingStart = afterParam.IndexOf(" :", StringComparison.Ordinal);
            if (trailingStart >= 0)
            {
                trailing = afterParam[(trailingStart + 2)..].ToString();
            }
            else
            {
                trailing = afterParam.ToString();
            }
        }

        return true;
    }

    private static string? NormalizeChannel(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim().TrimStart('#').ToLowerInvariant();
    }

    private static string SanitizeNoticeError(string rawLine, string? trailing)
    {
        var messageId = ExtractNoticeMessageId(rawLine);
        string text;
        if (!string.IsNullOrWhiteSpace(messageId) && !string.IsNullOrWhiteSpace(trailing))
        {
            text = messageId + ": " + trailing;
        }
        else if (!string.IsNullOrWhiteSpace(trailing))
        {
            text = trailing;
        }
        else if (!string.IsNullOrWhiteSpace(messageId))
        {
            text = messageId;
        }
        else
        {
            text = rawLine;
        }

        return SanitizeText(text, "notice");
    }

    private static string ExtractNoticeMessageId(string rawLine)
    {
        var trimmed = rawLine.TrimStart();
        if (trimmed.Length < 2 || trimmed[0] != '@')
        {
            return string.Empty;
        }

        var tagsEnd = trimmed.IndexOf(' ');
        var tags = tagsEnd < 0 ? trimmed[1..] : trimmed[1..tagsEnd];
        foreach (var tag in tags.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            if (tag.StartsWith("msg-id=", StringComparison.OrdinalIgnoreCase))
            {
                return tag["msg-id=".Length..];
            }
        }

        return string.Empty;
    }

    private static string SanitizeText(string? text, string fallback)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return fallback;
        }

        var builder = new StringBuilder(Math.Min(text.Length, MaxErrorLength));
        var previousWasSpace = false;
        foreach (var character in text)
        {
            if (char.IsControl(character) || char.IsWhiteSpace(character))
            {
                if (!previousWasSpace)
                {
                    builder.Append(' ');
                    previousWasSpace = true;
                }

                continue;
            }

            builder.Append(character);
            previousWasSpace = false;
            if (builder.Length >= MaxErrorLength)
            {
                break;
            }
        }

        var sanitized = builder.ToString().Trim();
        return sanitized.Length > 0 ? sanitized : fallback;
    }

    private static TimeSpan ResolvePositive(TimeSpan configured, TimeSpan fallback) =>
        configured > TimeSpan.Zero ? configured : fallback;
}
