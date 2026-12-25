using MARS.Discord.Application.Models;

namespace MARS.Discord.Infrastructure.Services.CommandMenu;

/// <summary>
/// Адаптер к Discord API для синхронизации slash-команд по гильдиям. Выделен
/// интерфейсом, чтобы сверку и обработку ошибок можно было проверить без сети.
/// </summary>
public interface IDiscordGuildCommandSync
{
    Task<IReadOnlyList<ulong>> GetGuildIdsAsync(CancellationToken cancellationToken);

    Task SyncGuildAsync(
        ulong guildId,
        IReadOnlyList<DiscordCommandDefinition> desired,
        CancellationToken cancellationToken
    );
}
