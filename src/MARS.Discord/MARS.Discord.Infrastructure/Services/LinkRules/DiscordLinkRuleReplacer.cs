using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using DSharpPlus;
using DSharpPlus.EventArgs;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Observability;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Shared.Kernel.Observability;
using MARS.Shared.Kernel.Text;
using static MARS.Shared.Constants.Discord.DiscordLinkRuleReplacerConstants;

namespace MARS.Discord.Infrastructure.Services.LinkRules;

/// <summary>
/// Применяет правила замены ссылок к сообщениям гильдий: публикует исправленные
/// ссылки ответом или вместо удалённого сообщения.
/// </summary>
/// <remarks>
/// Работает только в гильдиях: DM-сообщения не читаются интентами сервиса.
/// Удаление чужого сообщения требует права <c>Manage Messages</c>:
/// <see cref="LinkRuleAction.DeleteElseReply"/> при отказе удаления отвечает на
/// сообщение, а <see cref="LinkRuleAction.DeleteAndPost"/> ничего не публикует,
/// чтобы не оставить две копии ссылок.
/// </remarks>
public sealed class DiscordLinkRuleReplacer(
    IDiscordGatewayService gatewayService,
    ILinkRuleProvider ruleProvider,
    TimeProvider timeProvider,
    IBusinessActivityLogger businessActivity,
    ILogger<DiscordLinkRuleReplacer> logger
) : IHostedService
{
    /// <summary>Догон читает только сообщения за последние 72 часа.</summary>
    internal static readonly TimeSpan BackfillWindow = TimeSpan.FromHours(72);

    private static readonly TimeSpan BackfillChannelDelay = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan BackfillStopTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SeenLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan SeenCleanupInterval = TimeSpan.FromMinutes(1);

    internal TimeSpan ConnectionPollInterval { get; set; } = TimeSpan.FromSeconds(1);
    internal TimeSpan RulesRetryInitialDelay { get; set; } = TimeSpan.FromSeconds(1);
    internal TimeSpan RulesRetryMaxDelay { get; set; } = TimeSpan.FromSeconds(60);

    private readonly ConcurrentDictionary<
        (ulong ChannelId, ulong MessageId),
        DateTimeOffset
    > _seen = new();
    private readonly Lock _backfillStateLock = new();
    private readonly DiscordGatewaySignal _backfillSignal = new();
    private readonly SemaphoreSlim _backfillGate = new(1, 1);

    private DateTimeOffset _lastSeenCleanup;
    private bool _registered;
    private int _backfillStarted;
    private int _pendingBackfill;
    private bool _backfillPassStarted;
    private long _lastPassGeneration;
    private CancellationTokenSource? _backfillCts;
    private Task? _backfillTask;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_registered)
        {
            gatewayService.RegisterMessageCreatedHandler(HandleMessageCreatedAsync);
            gatewayService.RegisterConnectionEstablishedHandler(HandleConnectionEstablishedAsync);
            _registered = true;
        }

        // Догон не должен задерживать старт хоста: фоновый насос ждёт
        // подключения и сериализует проходы, перезапуская их после reconnect.
        if (Interlocked.Exchange(ref _backfillStarted, 1) == 0)
        {
            lock (_backfillStateLock)
            {
                _backfillPassStarted = false;
                _lastPassGeneration = 0;
            }

            Interlocked.Exchange(ref _pendingBackfill, 1);
            var cts = new CancellationTokenSource();
            _backfillCts = cts;
            _backfillTask = Task.Run(() => RunBackfillPumpAsync(cts.Token));
        }

        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        var cts = _backfillCts;
        var task = _backfillTask;

        if (cts is null && task is null)
        {
            return;
        }

        try
        {
            cts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Повторная остановка уже освободила CTS.
        }

        if (task is not null)
        {
            try
            {
                await task.WaitAsync(BackfillStopTimeout, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Хост остановлен: не ждём фоновый догон дольше отмены хоста.
            }
            catch (TimeoutException)
            {
                logger.LogWarning(
                    "Фоновый догон сообщений замены ссылок не завершился за {Timeout}",
                    BackfillStopTimeout
                );
            }
        }

        _backfillTask = null;
        _backfillCts = null;
        Interlocked.Exchange(ref _backfillStarted, 0);
        Interlocked.Exchange(ref _pendingBackfill, 0);
        lock (_backfillStateLock)
        {
            _backfillPassStarted = false;
            _lastPassGeneration = 0;
        }

        cts?.Dispose();
    }

    internal async Task RunBackfillWhenConnectedAsync(CancellationToken cancellationToken)
    {
        try
        {
            await WaitForConnectionAsync(cancellationToken);
            await BackfillAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Остановка хоста — штатное прерывание догона.
        }
        catch (Exception exception)
        {
            logger.LogError(
                "Ошибка догона сообщений замены ссылок Discord: {Error}",
                DiscordLogSanitizer.Describe(exception)
            );
        }
    }

    private Task HandleConnectionEstablishedAsync()
    {
        var shouldSignal = false;
        lock (_backfillStateLock)
        {
            if (_backfillPassStarted)
            {
                var generation = gatewayService.ConnectionGeneration;
                if (generation > _lastPassGeneration)
                {
                    Interlocked.Exchange(ref _pendingBackfill, 1);
                    shouldSignal = true;
                }
            }
        }

        if (shouldSignal)
        {
            _backfillSignal.Signal();
        }

        return Task.CompletedTask;
    }

    private async Task RunBackfillPumpAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var observedVersion = _backfillSignal.Version;
                if (Volatile.Read(ref _pendingBackfill) == 0)
                {
                    await _backfillSignal.WaitAsync(
                        observedVersion,
                        Timeout.InfiniteTimeSpan,
                        timeProvider,
                        cancellationToken
                    );
                    continue;
                }

                Interlocked.Exchange(ref _pendingBackfill, 0);
                try
                {
                    await WaitForConnectionAsync(cancellationToken);
                    lock (_backfillStateLock)
                    {
                        _lastPassGeneration = gatewayService.ConnectionGeneration;
                        _backfillPassStarted = true;
                        Interlocked.Exchange(ref _pendingBackfill, 0);
                    }

                    await BackfillAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    logger.LogError(
                        "Ошибка догона сообщений замены ссылок Discord: {Error}",
                        DiscordLogSanitizer.Describe(exception)
                    );
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Остановка хоста — штатное прерывание догона.
        }
    }

    /// <summary>
    /// Разово применяет правила к сообщениям, пришедшим пока бот был офлайн:
    /// в каналах включённых правил Discord, за последние <see cref="BackfillWindow"/>.
    /// Проходы сериализуются: параллельный догон не плодит ответы.
    /// </summary>
    internal async Task<DiscordLinkRuleBackfillReport> BackfillAsync(
        CancellationToken cancellationToken
    )
    {
        await _backfillGate.WaitAsync(cancellationToken);
        try
        {
            return await BackfillCoreAsync(cancellationToken);
        }
        finally
        {
            _backfillGate.Release();
        }
    }

    private async Task<DiscordLinkRuleBackfillReport> BackfillCoreAsync(
        CancellationToken cancellationToken
    )
    {
        var view = await LoadRulesForBackfillAsync(cancellationToken);

        if (!view.MasterEnabled || view.Rules.Count == 0)
        {
            logger.LogInformation(
                "Правила замены ссылок загружены, но пусты или выключены — догон сообщений не требуется"
            );
        }

        IReadOnlyList<ulong> guildTextChannelIds = [];

        if (NeedsGuildTextChannels(view))
        {
            await WaitForConnectionAsync(cancellationToken);

            try
            {
                var options = await gatewayService.ListGuildTextChannelsAsync(cancellationToken);
                guildTextChannelIds = ParseChannelIds(options);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    "Не удалось получить текстовые каналы гильдий для догона сообщений замены ссылок: {Error}",
                    DiscordLogSanitizer.Describe(exception)
                );
            }
        }

        var channels = CollectBackfillChannels(view, guildTextChannelIds);

        var scanned = 0;
        var matched = 0;
        var answered = 0;

        foreach (var channelId in channels)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (scanned > 0)
            {
                await Task.Delay(BackfillChannelDelay, timeProvider, cancellationToken);
            }

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await WaitForConnectionAsync(cancellationToken);

                try
                {
                    var messages = await gatewayService.GetChannelMessagesAsync(
                        channelId,
                        0,
                        BackfillMessageLimit,
                        cancellationToken
                    );

                    foreach (var history in messages.OrderBy(message => message.Id))
                    {
                        if (timeProvider.GetUtcNow() - history.Timestamp > BackfillWindow)
                        {
                            continue;
                        }

                        var message = ToMessage(history);
                        var replacement = await EvaluateAsync(message, cancellationToken);
                        if (replacement is null)
                        {
                            continue;
                        }

                        matched++;

                        // Ответ бота переживает рестарт, дедуп в памяти — нет.
                        if (
                            await gatewayService.HasOwnReplyAsync(
                                channelId,
                                message.MessageId,
                                cancellationToken
                            )
                        )
                        {
                            continue;
                        }

                        await ApplyAsync(
                            message,
                            replacement.Text,
                            replacement.Action,
                            cancellationToken
                        );
                        answered++;
                    }

                    scanned++;
                    break;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (DiscordGatewayUnavailableException)
                {
                    // Обрыв во время сканирования: канал не считается прочитанным
                    // и перечитывается после восстановления подключения.
                }
                catch (Exception exception)
                {
                    logger.LogWarning(
                        "Догон сообщений замены ссылок в канале {ChannelId} не выполнен: {Error}",
                        channelId,
                        DiscordLogSanitizer.Describe(exception)
                    );
                    scanned++;
                    break;
                }
            }
        }

        var report = new DiscordLinkRuleBackfillReport(scanned, matched, answered);

        logger.LogInformation(
            "Догон сообщений замены ссылок завершён: каналов {Channels}, сообщений {Matched}, ответов {Answered}",
            report.Channels,
            report.Matched,
            report.Answered
        );

        businessActivity.Log(
            new BusinessActivity
            {
                Category = "link-rules",
                Action = "discord-backfill-completed",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "service",
                ActorDisplayName = "MARS.Discord",
                Platform = "Discord",
                SubjectType = "link-rules",
                Summary = "завершил догон сообщений замены ссылок",
                Metadata = new Dictionary<string, string?>
                {
                    ["channels"] = report.Channels.ToString(CultureInfo.InvariantCulture),
                    ["matched"] = report.Matched.ToString(CultureInfo.InvariantCulture),
                    ["answered"] = report.Answered.ToString(CultureInfo.InvariantCulture),
                },
            }
        );

        return report;
    }

    /// <summary>
    /// Ждёт недоступные правила замены ссылок с ограниченным backoff, пока
    /// MARS.Settings не ответит успешно или хост не остановится.
    /// </summary>
    private async Task<LinkRulesView> LoadRulesForBackfillAsync(CancellationToken cancellationToken)
    {
        var attempt = 0;
        var delay = TimeSpan.FromTicks(
            Math.Min(RulesRetryInitialDelay.Ticks, RulesRetryMaxDelay.Ticks)
        );
        var failureLogged = false;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await WaitForConnectionAsync(cancellationToken);
            attempt++;

            var view = await ruleProvider.TryLoadAsync(cancellationToken);
            if (view is not null)
            {
                if (attempt > 1)
                {
                    logger.LogInformation(
                        "Правила замены ссылок для догона получены с попытки {Attempt}",
                        attempt
                    );
                }

                return view;
            }

            logger.LogWarning(
                "Правила замены ссылок недоступны для догона сообщений (попытка {Attempt}); повтор через {DelaySeconds} с",
                attempt,
                delay.TotalSeconds
            );

            if (!failureLogged)
            {
                failureLogged = true;
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "link-rules",
                        Action = "discord-backfill-rules-unavailable",
                        Outcome = BusinessActivityOutcome.Failed,
                        Level = BusinessActivityLevel.Error,
                        ActorType = "service",
                        ActorDisplayName = "MARS.Discord",
                        Platform = "Discord",
                        SubjectType = "link-rules",
                        Summary = "не удалось загрузить правила замены ссылок для догона сообщений",
                    }
                );
            }

            await Task.Delay(delay, timeProvider, cancellationToken);
            delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, RulesRetryMaxDelay.Ticks));
        }
    }

    private async Task WaitForConnectionAsync(CancellationToken cancellationToken)
    {
        (DiscordGatewayConnectionState State, string? Reason, string? Error)? lastLogged = null;

        while (!gatewayService.IsConnected)
        {
            var snapshot = gatewayService.GetGatewayStatus();
            var state = snapshot?.State ?? DiscordGatewayConnectionState.Disconnected;
            var reason = snapshot?.LastDisconnectReason;
            var error = snapshot?.LastError;
            var key = (State: state, Reason: reason, Error: error);

            if (lastLogged != key)
            {
                lastLogged = key;
                logger.LogWarning(
                    "Догон сообщений замены ссылок ожидает подключения Discord (состояние: {State}, причина: {Reason}, ошибка: {Error})",
                    state,
                    reason ?? "не указана",
                    error ?? "нет"
                );
            }

            await Task.Delay(ConnectionPollInterval, timeProvider, cancellationToken);
        }
    }

    /// <summary>
    /// Каналы догона: объединение по включённым правилам Discord.
    /// <list type="bullet">
    /// <item><description><c>Whitelist</c> — явно перечисленные чаты Discord правила
    /// (даже если их нет в списке каналов гильдий).</description></item>
    /// <item><description><c>All</c> — все текстовые каналы гильдий бота
    /// (<paramref name="guildTextChannelIds"/>).</description></item>
    /// <item><description><c>Blacklist</c> — все текстовые каналы гильдий бота, кроме
    /// перечисленных в правиле чатов Discord.</description></item>
    /// </list>
    /// Отключённые правила, правила без платформы Discord и чаты Telegram
    /// игнорируются. Каналы с нечисловым или нулевым id отбрасываются.
    /// </summary>
    internal static IReadOnlyList<ulong> CollectBackfillChannels(
        LinkRulesView view,
        IReadOnlyList<ulong> guildTextChannelIds
    )
    {
        if (!view.MasterEnabled || view.Rules.Count == 0)
        {
            return [];
        }

        var channels = new SortedSet<ulong>();

        foreach (var rule in view.Rules)
        {
            if (!rule.IsEnabled || (rule.Platforms & LinkRulePlatform.Discord) == 0)
            {
                continue;
            }

            if (rule.ChatScope == LinkRuleChatScope.All)
            {
                foreach (var channelId in guildTextChannelIds)
                {
                    if (channelId != 0)
                    {
                        channels.Add(channelId);
                    }
                }

                continue;
            }

            var listed = ParseDiscordChats(rule.Chats);

            if (rule.ChatScope == LinkRuleChatScope.Blacklist)
            {
                foreach (var channelId in guildTextChannelIds)
                {
                    if (channelId != 0 && !listed.Contains(channelId))
                    {
                        channels.Add(channelId);
                    }
                }

                continue;
            }

            if (rule.ChatScope == LinkRuleChatScope.Whitelist)
            {
                channels.UnionWith(listed);
            }
        }

        return [.. channels];
    }

    private static bool NeedsGuildTextChannels(LinkRulesView view) =>
        view.MasterEnabled
        && view.Rules.Any(rule =>
            rule.IsEnabled
            && (rule.Platforms & LinkRulePlatform.Discord) != 0
            && rule.ChatScope is LinkRuleChatScope.All or LinkRuleChatScope.Blacklist
        );

    private static IReadOnlyList<ulong> ParseChannelIds(IReadOnlyList<DiscordChannelOption> options)
    {
        var channels = new SortedSet<ulong>();

        foreach (var option in options)
        {
            if (
                ulong.TryParse(
                    option.Id,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var id
                )
                && id != 0
            )
            {
                channels.Add(id);
            }
        }

        return [.. channels];
    }

    private static HashSet<ulong> ParseDiscordChats(IReadOnlyList<LinkRuleChatRef> chats)
    {
        var channels = new HashSet<ulong>();

        foreach (var chat in chats)
        {
            if (chat.Platform != LinkRulePlatform.Discord)
            {
                continue;
            }

            if (
                ulong.TryParse(
                    chat.ExternalId,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var channelId
                )
                && channelId != 0
            )
            {
                channels.Add(channelId);
            }
        }

        return channels;
    }

    private static DiscordLinkRuleMessage ToMessage(DiscordHistoryMessage message) =>
        new(
            message.GuildId,
            message.ChannelId,
            message.ChannelName,
            message.Id,
            message.AuthorId,
            message.Username,
            message.DisplayName,
            message.IsBot,
            message.ReferenceMessageId,
            message.Content,
            message.HasAttachments,
            message.IsOwnMessage
        );

    private async Task HandleMessageCreatedAsync(DiscordClient client, MessageCreatedEventArgs args)
    {
        try
        {
            var message = args.Message;
            var author = args.Author;
            var channel = args.Channel;

            if (message is null || author is null || channel is null)
            {
                return;
            }

            var guild = args.Guild;
            string? displayName = null;

            if (guild is not null && guild.Members.TryGetValue(author.Id, out var member))
            {
                displayName = member.DisplayName;
            }

            displayName ??= author.GlobalName ?? author.Username;

            var replyToId = message.Reference?.Message?.Id ?? message.ReferencedMessage?.Id;
            var isOwnMessage = client.CurrentUser is { } self && self.Id == author.Id;

            await HandleAsync(
                new DiscordLinkRuleMessage(
                    guild?.Id ?? 0,
                    channel.Id,
                    channel.Name,
                    message.Id,
                    author.Id,
                    author.Username,
                    displayName,
                    author.IsBot,
                    replyToId,
                    message.Content ?? string.Empty,
                    message.Attachments is { Count: > 0 },
                    isOwnMessage
                ),
                CancellationToken.None
            );
        }
        catch (Exception exception)
        {
            logger.LogError(
                "Ошибка обработки сообщения правилами замены ссылок Discord: {Error}",
                DiscordLogSanitizer.Describe(exception)
            );
        }
    }

    internal async Task HandleAsync(
        DiscordLinkRuleMessage message,
        CancellationToken cancellationToken
    )
    {
        var replacement = await EvaluateAsync(message, cancellationToken);
        if (replacement is null)
        {
            return;
        }

        var applied = await ApplyAsync(
            message,
            replacement.Text,
            replacement.Action,
            cancellationToken
        );

        if (!applied)
        {
            return;
        }

        businessActivity.Log(
            new BusinessActivity
            {
                Category = "link-rules",
                Action = "discord-replacement-applied",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "user",
                ActorId = message.AuthorId.ToString(CultureInfo.InvariantCulture),
                ActorDisplayName = message.DisplayName ?? message.Username,
                Platform = "Discord",
                SubjectType = "discord-message",
                SubjectId = message.MessageId.ToString(CultureInfo.InvariantCulture),
                Summary = "заменил ссылки в сообщении Discord",
                Metadata = new Dictionary<string, string?>
                {
                    ["channelId"] = message.ChannelId.ToString(CultureInfo.InvariantCulture),
                    ["action"] = replacement.Action.ToString(),
                },
            }
        );
    }

    /// <summary>
    /// Общий путь живого сообщения и догона: фильтры, правила и выбор действия.
    /// <c>null</c> — сообщение не требует ответа.
    /// </summary>
    private async Task<PendingReplacement?> EvaluateAsync(
        DiscordLinkRuleMessage message,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(message.Text) || message.IsOwnMessage)
        {
            return null;
        }

        var view = await ruleProvider.GetAsync(cancellationToken);
        if (!view.MasterEnabled || view.Rules.Count == 0)
        {
            return null;
        }

        var variables = BuildVariables(message, timeProvider);
        var matches = LinkRuleEngine.Evaluate(
            message.Text,
            view.Rules,
            LinkRulePlatform.Discord,
            new LinkRuleContext(
                message.ChannelId.ToString(CultureInfo.InvariantCulture),
                message.IsBot,
                variables
            )
        );

        if (matches.Count == 0)
        {
            return null;
        }

        var text = BuildReplyText(matches);
        if (text.Length == 0)
        {
            return null;
        }

        var key = (message.ChannelId, message.MessageId);
        var now = timeProvider.GetUtcNow();
        if (!_seen.TryAdd(key, now))
        {
            return null;
        }

        CleanupSeen(now);

        var action = matches.OrderBy(match => match.Order).First().Action;

        // Удаление сообщения вместе с вложением уничтожило бы вложение,
        // которое бот не может вернуть; в этом случае отвечаем.
        if (message.HasAttachments)
        {
            action = LinkRuleAction.Reply;
        }

        return new PendingReplacement(text, action);
    }

    internal static IReadOnlyDictionary<string, string?> BuildVariables(
        DiscordLinkRuleMessage message,
        TimeProvider timeProvider
    )
    {
        var now = timeProvider.GetLocalNow();
        var hasGuild = message.GuildId != 0;
        var channelId = message.ChannelId.ToString(CultureInfo.InvariantCulture);
        var messageId = message.MessageId.ToString(CultureInfo.InvariantCulture);
        var authorId = message.AuthorId.ToString(CultureInfo.InvariantCulture);

        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["chatId"] = channelId,
            ["chatTitle"] = message.ChannelName,
            ["chatType"] = "guild",
            ["guildId"] = hasGuild ? message.GuildId.ToString(CultureInfo.InvariantCulture) : null,
            ["channelId"] = channelId,
            ["channelMention"] = $"<#{channelId}>",
            ["messageId"] = messageId,
            ["userId"] = authorId,
            ["username"] = message.Username,
            ["displayName"] = message.DisplayName,
            ["userMention"] = $"<@{authorId}>",
            ["messageLink"] = hasGuild
                ? $"https://discord.com/channels/{message.GuildId.ToString(CultureInfo.InvariantCulture)}/{channelId}/{messageId}"
                : null,
            ["replyToId"] = message.ReplyToId?.ToString(CultureInfo.InvariantCulture),
            ["isBot"] = message.IsBot ? "true" : "false",
            ["date"] = now.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
            ["time"] = now.ToString("HH:mm", CultureInfo.InvariantCulture),
        };
    }

    /// <summary>
    /// Объединяет ссылки всех сработавших правил без повторов, по одной в
    /// строке, и обрезает по целым строкам до лимита Discord.
    /// </summary>
    internal static string BuildReplyText(IReadOnlyList<LinkRuleMatch> matches)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var builder = new StringBuilder();

        foreach (var match in matches)
        {
            foreach (var link in match.Links)
            {
                if (string.IsNullOrEmpty(link) || !seen.Add(link))
                {
                    continue;
                }

                var extra = builder.Length == 0 ? link.Length : link.Length + 1;
                if (builder.Length + extra > MaxReplyLength)
                {
                    return builder.ToString();
                }

                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }

                builder.Append(link);
            }
        }

        return builder.ToString();
    }

    private async Task<bool> ApplyAsync(
        DiscordLinkRuleMessage message,
        string text,
        LinkRuleAction action,
        CancellationToken cancellationToken
    )
    {
        switch (action)
        {
            case LinkRuleAction.DeleteAndPost:
            case LinkRuleAction.DeleteElseReply:
                var deleted = await gatewayService.DeleteMessageAsync(
                    message.ChannelId,
                    message.MessageId,
                    cancellationToken
                );

                if (!deleted.Success)
                {
                    logger.LogWarning(
                        "Не удалось удалить сообщение {MessageId} в канале {ChannelId}: {Reason}",
                        message.MessageId,
                        message.ChannelId,
                        deleted.Message
                    );

                    if (action == LinkRuleAction.DeleteElseReply)
                    {
                        return await SendReplyAsync(message, text, cancellationToken);
                    }

                    return false;
                }

                var posted = await gatewayService.SendMessageAsync(
                    message.ChannelId,
                    text,
                    cancellationToken
                );

                if (!posted.Success)
                {
                    logger.LogWarning(
                        "Не удалось отправить заменённые ссылки в канал {ChannelId}: {Reason}",
                        message.ChannelId,
                        posted.Message
                    );
                }

                return posted.Success;

            default:
                return await SendReplyAsync(message, text, cancellationToken);
        }
    }

    private async Task<bool> SendReplyAsync(
        DiscordLinkRuleMessage message,
        string text,
        CancellationToken cancellationToken
    )
    {
        var result = await gatewayService.SendReplyAsync(
            message.ChannelId,
            text,
            message.MessageId,
            cancellationToken
        );

        if (!result.Success)
        {
            logger.LogWarning(
                "Не удалось ответить заменёнными ссылками в канал {ChannelId}: {Reason}",
                message.ChannelId,
                result.Message
            );
        }

        return result.Success;
    }

    private void CleanupSeen(DateTimeOffset now)
    {
        if (_seen.Count < 256 || now - _lastSeenCleanup < SeenCleanupInterval)
        {
            return;
        }

        _lastSeenCleanup = now;

        foreach (var entry in _seen)
        {
            if (now - entry.Value > SeenLifetime)
            {
                _seen.TryRemove(entry.Key, out _);
            }
        }
    }

    private sealed record PendingReplacement(string Text, LinkRuleAction Action);
}
