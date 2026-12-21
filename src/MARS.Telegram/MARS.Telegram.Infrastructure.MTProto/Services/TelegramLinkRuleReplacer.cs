using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using MARS.Shared.Constants.Telegram;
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
/// Действия с удалением различаются строго: <see cref="LinkRuleAction.DeleteAndPost"/>
/// публикует замену только после успешного удаления (иначе в чате остались бы две
/// копии ссылок), а <see cref="LinkRuleAction.DeleteElseReply"/> при отказе
/// удаления отвечает на исходное сообщение.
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

    /// <summary>Порог, после которого словарь отметок чистится от просроченных.</summary>
    private const int CleanupThreshold = 256;

    private static readonly TimeSpan DedupTtl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan DedupCleanupInterval = TimeSpan.FromMinutes(1);

    private static readonly string[] ProfileVariables =
    [
        LinkRuleVariablesConstants.Username,
        LinkRuleVariablesConstants.FirstName,
        LinkRuleVariablesConstants.LastName,
        LinkRuleVariablesConstants.DisplayName,
        LinkRuleVariablesConstants.UserMention,
        LinkRuleVariablesConstants.IsBot,
    ];

    private readonly ConcurrentDictionary<(long ChatId, int MessageId), DateTimeOffset> _processed =
        new();

    private DateTimeOffset _lastCleanup;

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
        if (string.IsNullOrWhiteSpace(message.Text) || message.IsOutgoing)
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

        // Дедуп ставится только после того, как выяснилось, что правило вообще
        // есть: иначе выключенная фича или лежащий Settings помечали бы сообщение
        // обработанным на десять минут, и после восстановления его бы пропустили.
        if (!TryBegin(message.ChatId, message.MessageId))
        {
            return;
        }

        var profile = await LoadProfileAsync(client, message, telegramRules, cancellationToken);
        var chatTitle = await LoadChatTitleAsync(message, telegramRules, cancellationToken);
        var variables = BuildVariables(message, profile, chatTitle, timeProvider);

        var context = new LinkRuleContext(
            message.BotApiChatId.ToString(CultureInfo.InvariantCulture),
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

        var text = BuildReplyText(matches);
        if (text.Length == 0)
        {
            return;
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
                // Строго: не удалили — не публикуем, иначе в чате останутся две
                // копии ссылок. Откат на ответ делает только DeleteElseReply.
                if (await TryDeleteAsync(client, message, cancellationToken))
                {
                    await client.SendTextAsync(
                        message.Peer,
                        plainText,
                        entities,
                        cancellationToken
                    );
                }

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

    /// <summary>
    /// Объединяет ссылки всех сработавших правил без повторов, по одной в строке,
    /// и обрезает по целым строкам до лимита сообщения: посимвольная обрезка
    /// ломала бы последний URL.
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
                if (builder.Length + extra > MaxMessageLength)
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
        var fallback = message.BotApiChatId.ToString(CultureInfo.InvariantCulture);
        var needed = rules.Any(rule =>
            References(rule.Replacement, LinkRuleVariablesConstants.ChatTitle)
        );

        if (!needed)
        {
            return fallback;
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var title = await db
            .TelegramPeers.AsNoTracking()
            .Where(peer => peer.Id == message.BotApiChatId)
            .Select(peer => peer.Title)
            .FirstOrDefaultAsync(cancellationToken);

        return string.IsNullOrWhiteSpace(title) ? fallback : title;
    }

    internal static Dictionary<string, string?> BuildVariables(
        TelegramIncomingMessage message,
        TelegramUserProfile? profile,
        string chatTitle,
        TimeProvider timeProvider
    )
    {
        var now = timeProvider.GetLocalNow();
        var chatId = message.BotApiChatId.ToString(CultureInfo.InvariantCulture);
        var messageId = message.MessageId.ToString(CultureInfo.InvariantCulture);
        var userId = message.SenderUserId?.ToString(CultureInfo.InvariantCulture);
        var messageLink = BuildMessageLink(message);

        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [LinkRuleVariablesConstants.ChatId] = chatId,
            [LinkRuleVariablesConstants.ChatTitle] = chatTitle,
            [LinkRuleVariablesConstants.ChatType] = message.IsChannelPost ? "channel" : "chat",
            [LinkRuleVariablesConstants.MessageId] = messageId,
            [LinkRuleVariablesConstants.UserId] = userId,
            [LinkRuleVariablesConstants.Username] = profile?.Username,
            [LinkRuleVariablesConstants.FirstName] = profile?.FirstName,
            [LinkRuleVariablesConstants.LastName] = profile?.LastName,
            [LinkRuleVariablesConstants.DisplayName] = profile?.DisplayName,
            [LinkRuleVariablesConstants.UserMention] = userId is null
                ? null
                : $"tg://user?id={userId}",
            [LinkRuleVariablesConstants.ChatMention] = messageLink,
            [LinkRuleVariablesConstants.MessageLink] = messageLink,
            [LinkRuleVariablesConstants.ReplyToId] = message.ReplyToMessageId?.ToString(
                CultureInfo.InvariantCulture
            ),
            [LinkRuleVariablesConstants.IsBot] =
                profile is null ? null
                : profile.IsBot ? "true"
                : "false",
            [LinkRuleVariablesConstants.Date] = now.ToString(
                "dd.MM.yyyy",
                CultureInfo.InvariantCulture
            ),
            [LinkRuleVariablesConstants.Time] = now.ToString("HH:mm", CultureInfo.InvariantCulture),
        };
    }

    /// <summary>
    /// Удаляет исходное сообщение. Отказ логируется и не бросается: решение, что
    /// делать дальше, принимает действие правила, а не удаление.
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

        Cleanup(now);

        return _processed.TryAdd((chatId, messageId), now + DedupTtl);
    }

    /// <summary>
    /// Чистит просроченные отметки не на каждом сообщении: обход всего словаря
    /// был бы O(n) на каждое входящее. Порог и интервал — как в Discord.
    /// </summary>
    private void Cleanup(DateTimeOffset now)
    {
        if (_processed.Count < CleanupThreshold || now - _lastCleanup < DedupCleanupInterval)
        {
            return;
        }

        _lastCleanup = now;

        foreach (var entry in _processed)
        {
            if (entry.Value <= now)
            {
                _processed.TryRemove(entry.Key, out _);
            }
        }
    }

    private static string? BuildMessageLink(TelegramIncomingMessage message)
    {
        // Адрес t.me/c существует у канала и супергруппы: оба приходят как
        // InputPeerChannel. В личке и обычной группе он вёл бы в никуда.
        if (message.Peer is not TL.InputPeerChannel)
        {
            return null;
        }

        var chat = message.BotApiChatId.ToString(CultureInfo.InvariantCulture);
        if (chat.StartsWith("-100", StringComparison.Ordinal))
        {
            chat = chat[4..];
        }

        return $"https://t.me/c/{chat}/{message.MessageId.ToString(CultureInfo.InvariantCulture)}";
    }

    private static bool References(string? replacement, string variable) =>
        replacement is not null
        && replacement.Contains("{" + variable + "}", StringComparison.Ordinal);
}
