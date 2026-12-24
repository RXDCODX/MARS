using DSharpPlus.Entities;
using MARS.Discord.Application.Models;
using MARS.Discord.Infrastructure.Services.Gateway;

namespace MARS.Discord.Infrastructure.Services.CommandMenu;

/// <summary>
/// Синхронизирует меню slash-команд одной гильдии через DSharpPlus: читает
/// текущие команды приложения, строит план и применяет create/update/delete.
/// </summary>
public sealed class DiscordGuildCommandSync(IDiscordGatewayService gatewayService)
    : IDiscordGuildCommandSync
{
    public async Task<IReadOnlyList<ulong>> GetGuildIdsAsync(CancellationToken cancellationToken)
    {
        var client = await gatewayService.EnsureConnectedAsync(cancellationToken);

        if (client is null)
        {
            throw new InvalidOperationException("Discord клиент не подключён.");
        }

        return client.Guilds.Keys.ToArray();
    }

    public async Task SyncGuildAsync(
        ulong guildId,
        IReadOnlyList<DiscordCommandDefinition> desired,
        CancellationToken cancellationToken
    )
    {
        var client = await gatewayService.EnsureConnectedAsync(cancellationToken);

        if (client is null)
        {
            throw new InvalidOperationException("Discord клиент не подключён.");
        }

        if (!client.Guilds.TryGetValue(guildId, out var guild))
        {
            throw new InvalidOperationException($"Гильдия Discord {guildId} не найдена.");
        }

        var existing = await guild.GetApplicationCommandsAsync().WaitAsync(cancellationToken);
        var plan = DiscordCommandReconciler.BuildPlan(
            existing.Select(DiscordApplicationCommandMapper.ToSnapshot),
            desired
        );

        foreach (var definition in plan.Create)
        {
            await guild
                .CreateApplicationCommandAsync(
                    DiscordApplicationCommandMapper.ToApplicationCommand(definition)
                )
                .WaitAsync(cancellationToken);
        }

        foreach (var update in plan.Update)
        {
            var options = DiscordApplicationCommandMapper.ToOptions(update.Desired);
            var permissions = DiscordApplicationCommandMapper.GetDefaultMemberPermissions(
                update.Desired.IsAdmin
            );

            await guild
                .EditApplicationCommandAsync(
                    update.Existing.Id,
                    model =>
                    {
                        model.Name = update.Desired.Name;
                        model.Description = update.Desired.Description;
                        model.Options = new Optional<
                            IReadOnlyList<DiscordApplicationCommandOption>
                        >(options);
                        model.DefaultMemberPermissions = new Optional<DiscordPermissions?>(
                            permissions
                        );
                    }
                )
                .WaitAsync(cancellationToken);
        }

        foreach (var stale in plan.Delete)
        {
            await client
                .DeleteGuildApplicationCommandAsync(guildId, stale.Id)
                .WaitAsync(cancellationToken);
        }
    }
}
