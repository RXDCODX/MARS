using System.Collections.Concurrent;
using System.Globalization;
using MARS.Shared.Kernel.Text;
using MARS.Telegram.Application.LinkRules;
using MARS.Telegram.Application.Services;
using MARS.Telegram.Infrastructure.MTProto.BotService;
using MARS.Telegram.Infrastructure.MTProto.Messaging;
using MARS.Telegram.Infrastructure.MTProto.Models;
using MARS.Telegram.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MARS.Telegram.Infrastructure.MTProto.Services;

/// <summary>
/// Публикует исправленные ссылки, когда сообщение в чужом чате попало под правило
/// замены: ответом, вместо удалённого сообщения или с откатом на ответ.
/// </summary>
/// <remarks>
/// <para>
/// Правила приходят из MARS.Settings снимком с TTL-кэшем, поэтому обработчик не
/// знает ни о gRPC, ни о панели настроек. Решение «что менять» принимает общий
/// <see cref="LinkRuleEngine"/> — тот же, что у Discord.
/// </para>
/// <para>
/// Обработчик стоит в цепочке других и не должен её ронять: сетевые и Telegram-
/// ошибки логируются, а сообщение просто остаётся без замены.
/// </para>
/// </remarks>
public sealed class TelegramLinkRuleReplacer(
    ILinkRuleProvider provider,
    IDbContextFactory<ChatDbContext> dbContextFactory,
    TimeProvider timeProvider,
    ILogger<TelegramLinkRuleReplacer> logger
) : ITelegramIncomingHandler
{
    private const int MaxMessageLength = 4096;
    private static readonly TimeSpan DedupTtl = TimeSpan.FromMinutes(10);

    private static readonly string[] ProfileVariables =
    [
        LinkRuleVariables.Username,
        LinkRuleVariables.FirstName,
        LinkRuleVariables.LastName,
        LinkRuleVariables.DisplayName,
        LinkRuleVariables.UserMention,
        LinkRuleVariables.IsBot,
    ];

    private readonly ConcurrentDictionary<(long ChatId, int MessageId), DateTimeOffset> _processed =
        new();

    public async Task HandleAsync(
        ITelegramBotConnection client,
        TelegramIncomingMessage message,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await HandleCoreAsync(client, message, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                exception,
                "Не удалось применить правила замены ссылок к сообщению {ChatId}/{MessageId}",
                message.ChatId,
                message.MessageId
            );
        }
    }

    private async Task HandleCoreAsync(
        ITelegramBotConnection client,
        TelegramIncomingMessage message,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(message.Text))
        {
            return;
        }

        if (!TryBegin(message.ChatId, message.MessageId))
        {
            return;
        }

        var view = await provider.GetAsync(cancellationToken);
        if (!view.MasterEnabled || view.Rules.Count == 0)
        {
            return;
        }

        var telegramRules = view
            .Rules.Where(rule =>
                rule.IsEnabled && (rule.Platforms & LinkRulePlatform.Telegram) != 0
            )
            .ToList();

        if (telegramRules.Count == 0)
        {
            return;
        }

        var profile = await LoadProfileAsync(client, message, telegramRules, cancellationToken);
        var chatTitle = await LoadChatTitleAsync(message, telegramRules, cancellationToken);
        var variables = BuildVariables(message, profile, chatTitle);

        var context = new LinkRuleContext(
            message.ChatId.ToString(CultureInfo.InvariantCulture),
            profile?.IsBot ?? false,
            variables
        );

        var matches = LinkRuleEngine.Evaluate(
            message.Text,
            telegramRules,
            LinkRulePlatform.Telegram,
            context
        );

        if (matches.Count == 0)
        {
            return;
        }

        var links = new List<string>();
        foreach (var match in matches)
        {
            foreach (var link in match.Links)
            {
                if (!links.Contains(link, StringComparer.Ordinal))
                {
                    links.Add(link);
                }
            }
        }

        if (links.Count == 0)
        {
            return;
        }

        var text = string.Join('\n', links);
        if (text.Length > MaxMessageLength)
        {
            text = text[..MaxMessageLength];
        }

        var action = matches.OrderBy(match => match.Order).First().Action;

        // Медиа не удаляем: вместе с сообщением пропали бы фото и документ,
        // к которым относился текст. Ответ оставляет исходное на месте.
        if (message.HasMedia)
        {
            action = LinkRuleAction.Reply;
        }

        var plainText = RenderHtml(text, out var entities);

        switch (action)
        {
            case LinkRuleAction.Reply:
                await client.SendReplyTextAsync(
                    message.Peer,
                    plainText,
                    message.MessageId,
                    entities,
                    cancellationToken
                );
                break;

            case LinkRuleAction.DeleteAndPost:
                await TryDeleteAsync(client, message, cancellationToken);
                await client.SendTextAsync(message.Peer, plainText, entities, cancellationToken);
                break;

            case LinkRuleAction.DeleteElseReply:
                if (!await TryDeleteAsync(client, message, cancellationToken))
                {
                    await client.SendReplyTextAsync(
                        message.Peer,
                        plainText,
                        message.MessageId,
                        entities,
                        cancellationToken
                    );
                    break;
                }

                await client.SendTextAsync(message.Peer, plainText, entities, cancellationToken);
                break;
        }
    }

    private async Task<TelegramUserProfile?> LoadProfileAsync(
        ITelegramBotConnection client,
        TelegramIncomingMessage message,
        IReadOnlyCollection<LinkRuleDefinition> rules,
        CancellationToken cancellationToken
    )
    {
        var needed = rules.Any(rule =>
            rule.IgnoreBots
            || ProfileVariables.Any(variable => References(rule.Replacement, variable))
        );

        if (!needed || message.SenderUserId is not { } senderId)
        {
            return null;
        }

        return await client.GetUserAsync(senderId, cancellationToken);
    }

    private async Task<string> LoadChatTitleAsync(
        TelegramIncomingMessage message,
        IReadOnlyCollection<LinkRuleDefinition> rules,
        CancellationToken cancellationToken
    )
    {
        var fallback = message.ChatId.ToString(CultureInfo.InvariantCulture);
        var needed = rules.Any(rule => References(rule.Replacement, LinkRuleVariables.ChatTitle));

        if (!needed)
        {
            return fallback;
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var title = await db
            .TelegramPeers.AsNoTracking()
            .Where(peer => peer.Id == message.ChatId)
            .Select(peer => peer.Title)
            .FirstOrDefaultAsync(cancellationToken);

        return string.IsNullOrWhiteSpace(title) ? fallback : title;
    }

    private Dictionary<string, string?> BuildVariables(
        TelegramIncomingMessage message,
        TelegramUserProfile? profile,
        string chatTitle
    )
    {
        var now = timeProvider.GetLocalNow();
        var chatId = message.ChatId.ToString(CultureInfo.InvariantCulture);
        var messageId = message.MessageId.ToString(CultureInfo.InvariantCulture);
        var userId = message.SenderUserId?.ToString(CultureInfo.InvariantCulture);
        var messageLink = BuildMessageLink(message.ChatId, message.MessageId);

        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [LinkRuleVariables.ChatId] = chatId,
            [LinkRuleVariables.ChatTitle] = chatTitle,
            [LinkRuleVariables.ChatType] = message.IsChannelPost ? "channel" : "chat",
            [LinkRuleVariables.MessageId] = messageId,
            [LinkRuleVariables.UserId] = userId,
            [LinkRuleVariables.Username] = profile?.Username,
            [LinkRuleVariables.FirstName] = profile?.FirstName,
            [LinkRuleVariables.LastName] = profile?.LastName,
            [LinkRuleVariables.DisplayName] = profile?.DisplayName,
            [LinkRuleVariables.UserMention] = userId is null ? null : $"tg://user?id={userId}",
            [LinkRuleVariables.ChatMention] = message.IsChannelPost ? messageLink : null,
            [LinkRuleVariables.MessageLink] = messageLink,
            [LinkRuleVariables.ReplyToId] = message.ReplyToMessageId?.ToString(
                CultureInfo.InvariantCulture
            ),
            [LinkRuleVariables.IsBot] =
                profile is null ? null
                : profile.IsBot ? "true"
                : "false",
            [LinkRuleVariables.Date] = now.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
            [LinkRuleVariables.Time] = now.ToString("HH:mm", CultureInfo.InvariantCulture),
        };
    }

    /// <summary>
    /// Удаляет исходное сообщение. Отказ не прерывает замену: сообщение может
    /// быть уже удалено модератором или у бота нет прав, и тогда текст всё равно
    /// лучше опубликовать.
    /// </summary>
    private async Task<bool> TryDeleteAsync(
        ITelegramBotConnection client,
        TelegramIncomingMessage message,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await client.DeleteMessagesAsync(message.Peer, [message.MessageId], cancellationToken);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(
                exception,
                "Не удалось удалить сообщение {ChatId}/{MessageId} для замены ссылок",
                message.ChatId,
                message.MessageId
            );
            return false;
        }
    }

    /// <summary>
    /// Разбирает разметку вывода правила. Некорректный HTML не должен терять
    /// замену: строка уходит как есть, а ошибка видна в журнале.
    /// </summary>
    private string RenderHtml(string html, out TL.MessageEntity[]? entities)
    {
        try
        {
            var text = HtmlMessageEntities.Parse(html, out var parsed);
            entities = parsed;
            return text;
        }
        catch (FormatException exception)
        {
            logger.LogWarning(exception, "Разметка замены ссылок не разобрана");
            entities = null;
            return html;
        }
    }

    /// <summary>
    /// Не обрабатывает повторную доставку того же сообщения. Хранит отметки
    /// десять минут — дольше повтор одного обновления не приходит, а память не
    /// растёт от истории чата.
    /// </summary>
    private bool TryBegin(long chatId, int messageId)
    {
        var now = timeProvider.GetUtcNow();

        foreach (var entry in _processed)
        {
            if (entry.Value <= now)
            {
                _processed.TryRemove(entry.Key, out _);
            }
        }

        return _processed.TryAdd((chatId, messageId), now + DedupTtl);
    }

    private static string BuildMessageLink(long chatId, int messageId)
    {
        var chat = chatId.ToString(CultureInfo.InvariantCulture);
        if (chat.StartsWith("-100", StringComparison.Ordinal))
        {
            chat = chat[4..];
        }
        else if (chat.StartsWith('-'))
        {
            chat = chat[1..];
        }

        return $"https://t.me/c/{chat}/{messageId.ToString(CultureInfo.InvariantCulture)}";
    }

    private static bool References(string? replacement, string variable) =>
        replacement is not null
        && replacement.Contains("{" + variable + "}", StringComparison.Ordinal);
}
