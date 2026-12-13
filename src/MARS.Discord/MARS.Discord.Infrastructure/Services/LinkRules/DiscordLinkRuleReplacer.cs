using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using DSharpPlus;
using DSharpPlus.EventArgs;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Shared.Kernel.Text;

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
    ILogger<DiscordLinkRuleReplacer> logger
) : IHostedService
{
    /// <summary>Предел длины сообщения Discord.</summary>
    internal const int MaxReplyLength = 2000;

    private static readonly TimeSpan SeenLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan SeenCleanupInterval = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<
        (ulong ChannelId, ulong MessageId),
        DateTimeOffset
    > _seen = new();

    private DateTimeOffset _lastSeenCleanup;
    private bool _registered;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_registered)
        {
            gatewayService.RegisterMessageCreatedHandler(HandleMessageCreatedAsync);
            _registered = true;
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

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
                exception,
                "Ошибка обработки сообщения правилами замены ссылок Discord"
            );
        }
    }

    internal async Task HandleAsync(
        DiscordLinkRuleMessage message,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(message.Text) || message.IsOwnMessage)
        {
            return;
        }

        var view = await ruleProvider.GetAsync(cancellationToken);
        if (!view.MasterEnabled || view.Rules.Count == 0)
        {
            return;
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
            return;
        }

        var text = BuildReplyText(matches);
        if (text.Length == 0)
        {
            return;
        }

        var key = (message.ChannelId, message.MessageId);
        var now = timeProvider.GetUtcNow();
        if (!_seen.TryAdd(key, now))
        {
            return;
        }

        CleanupSeen(now);

        var action = matches.OrderBy(match => match.Order).First().Action;

        // Удаление сообщения вместе с вложением уничтожило бы вложение,
        // которое бот не может вернуть; в этом случае отвечаем.
        if (message.HasAttachments)
        {
            action = LinkRuleAction.Reply;
        }

        await ApplyAsync(message, text, action, cancellationToken);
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

    private async Task ApplyAsync(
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
                        await SendReplyAsync(message, text, cancellationToken);
                    }

                    return;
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

                return;

            default:
                await SendReplyAsync(message, text, cancellationToken);
                return;
        }
    }

    private async Task SendReplyAsync(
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
}
