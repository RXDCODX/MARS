namespace MARS.Discord.Infrastructure.Services.LinkRules;

/// <summary>
/// Сообщение гильдии в виде, не зависящем от DSharpPlus: так правила проверяются
/// тестами без живого Discord-клиента.
/// </summary>
internal sealed record DiscordLinkRuleMessage(
    ulong GuildId,
    ulong ChannelId,
    string? ChannelName,
    ulong MessageId,
    ulong AuthorId,
    string? Username,
    string? DisplayName,
    bool IsBot,
    ulong? ReplyToId,
    string Text,
    bool HasAttachments,
    bool IsOwnMessage
);
