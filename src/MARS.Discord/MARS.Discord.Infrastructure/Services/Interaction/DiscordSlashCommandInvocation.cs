namespace MARS.Discord.Infrastructure.Services.Interaction;

/// <summary>
/// Данные вызова slash-команды, извлечённые из interaction до входа в
/// тестируемую логику пересылки.
/// </summary>
public sealed record DiscordSlashCommandInvocation(
    string CommandName,
    string Input,
    bool IsDirectMessage,
    bool IsAdministrator,
    ulong UserId,
    string UserName,
    string DisplayName,
    ulong ChannelId
);
