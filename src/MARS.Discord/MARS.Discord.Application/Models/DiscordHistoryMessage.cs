namespace MARS.Discord.Application.Models;

/// <summary>
/// Сообщение из истории канала в виде, не зависящем от DSharpPlus: по нему
/// догон правил замены ссылок повторяет оценку и действие живого пути.
/// </summary>
public sealed record DiscordHistoryMessage(
    ulong Id,
    ulong GuildId,
    ulong ChannelId,
    string? ChannelName,
    ulong AuthorId,
    string? Username,
    string? DisplayName,
    bool IsBot,
    ulong? ReferenceMessageId,
    string Content,
    DateTimeOffset Timestamp,
    bool HasAttachments,
    bool IsOwnMessage
);
