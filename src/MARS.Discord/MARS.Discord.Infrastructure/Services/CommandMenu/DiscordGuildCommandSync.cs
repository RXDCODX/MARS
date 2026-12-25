using System.Diagnostics.CodeAnalysis;
using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.Net.Models;
using MARS.Discord.Application.Models;
using MARS.Discord.Infrastructure.Services.Gateway;

namespace MARS.Discord.Infrastructure.Services.CommandMenu;

/// <summary>
/// Синхронизирует меню slash-команд одной гильдии через DSharpPlus: читает
/// текущие команды приложения, строит план и применяет create/update/delete.
/// </summary>
public sealed class DiscordGuildCommandSync : IDiscordGuildCommandSync
{
    private readonly IDiscordGatewayService _gatewayService;
    private readonly IGuildCommandApi _api;

    public DiscordGuildCommandSync(IDiscordGatewayService gatewayService)
        : this(gatewayService, new DSharpPlusGuildCommandApi()) { }

    internal DiscordGuildCommandSync(IDiscordGatewayService gatewayService, IGuildCommandApi api)
    {
        _gatewayService = gatewayService;
        _api = api;
    }

    public async Task<IReadOnlyList<ulong>> GetGuildIdsAsync(CancellationToken cancellationToken)
    {
        var client = await GetConnectedClientAsync(cancellationToken);

        return client.Guilds.Keys.ToArray();
    }

    public async Task SyncGuildAsync(
        ulong guildId,
        IReadOnlyList<DiscordCommandDefinition> desired,
        CancellationToken cancellationToken
    )
    {
        var client = await GetConnectedClientAsync(cancellationToken);

        if (!client.Guilds.TryGetValue(guildId, out var guild))
        {
            throw new InvalidOperationException($"Гильдия Discord {guildId} не найдена.");
        }

        var existing = await _api.GetApplicationCommandsAsync(guild, cancellationToken);
        var plan = DiscordCommandReconciler.BuildPlan(
            existing.Select(DiscordApplicationCommandMapper.ToSnapshot),
            desired
        );

        foreach (var definition in plan.Create)
        {
            await _api.CreateApplicationCommandAsync(
                guild,
                DiscordApplicationCommandMapper.ToApplicationCommand(definition),
                cancellationToken
            );
        }

        foreach (var update in plan.Update)
        {
            await _api.EditApplicationCommandAsync(
                guild,
                update.Existing.Id,
                model =>
                {
                    model.Name = update.Desired.Name;
                    model.Description = update.Desired.Description;
                    model.Options = new Optional<IReadOnlyList<DiscordApplicationCommandOption>>(
                        DiscordApplicationCommandMapper.ToOptions(update.Desired)
                    );
                    model.DefaultMemberPermissions = new Optional<DiscordPermissions?>(
                        DiscordApplicationCommandMapper.GetDefaultMemberPermissions(
                            update.Desired.IsAdmin
                        )
                    );
                },
                cancellationToken
            );
        }

        foreach (var stale in plan.Delete)
        {
            await _api.DeleteApplicationCommandAsync(client, guildId, stale.Id, cancellationToken);
        }
    }

    private async Task<DiscordClient> GetConnectedClientAsync(CancellationToken cancellationToken)
    {
        var client = await _gatewayService.EnsureConnectedAsync(cancellationToken);

        if (client is null)
        {
            throw new InvalidOperationException("Discord клиент не подключён.");
        }

        return client;
    }

    internal interface IGuildCommandApi
    {
        Task<IReadOnlyList<DiscordApplicationCommand>> GetApplicationCommandsAsync(
            DiscordGuild guild,
            CancellationToken cancellationToken
        );

        Task CreateApplicationCommandAsync(
            DiscordGuild guild,
            DiscordApplicationCommand command,
            CancellationToken cancellationToken
        );

        Task EditApplicationCommandAsync(
            DiscordGuild guild,
            ulong commandId,
            Action<ApplicationCommandEditModel> edit,
            CancellationToken cancellationToken
        );

        Task DeleteApplicationCommandAsync(
            DiscordClient client,
            ulong guildId,
            ulong commandId,
            CancellationToken cancellationToken
        );
    }

    [ExcludeFromCodeCoverage]
    private sealed class DSharpPlusGuildCommandApi : IGuildCommandApi
    {
        public Task<IReadOnlyList<DiscordApplicationCommand>> GetApplicationCommandsAsync(
            DiscordGuild guild,
            CancellationToken cancellationToken
        ) => guild.GetApplicationCommandsAsync().WaitAsync(cancellationToken);

        public Task CreateApplicationCommandAsync(
            DiscordGuild guild,
            DiscordApplicationCommand command,
            CancellationToken cancellationToken
        ) => guild.CreateApplicationCommandAsync(command).WaitAsync(cancellationToken);

        public Task EditApplicationCommandAsync(
            DiscordGuild guild,
            ulong commandId,
            Action<ApplicationCommandEditModel> edit,
            CancellationToken cancellationToken
        ) => guild.EditApplicationCommandAsync(commandId, edit).WaitAsync(cancellationToken);

        public Task DeleteApplicationCommandAsync(
            DiscordClient client,
            ulong guildId,
            ulong commandId,
            CancellationToken cancellationToken
        ) =>
            client
                .DeleteGuildApplicationCommandAsync(guildId, commandId)
                .WaitAsync(cancellationToken);
    }
}
