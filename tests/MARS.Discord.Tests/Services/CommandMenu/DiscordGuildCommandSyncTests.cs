using DSharpPlus;
using DSharpPlus.Entities;
using DSharpPlus.Net.Models;
using MARS.Discord.Application.Models;
using MARS.Discord.Infrastructure.Services.CommandMenu;
using MARS.Discord.Infrastructure.Services.Gateway;
using Moq;

namespace MARS.Discord.Tests.Services.CommandMenu;

public sealed class DiscordGuildCommandSyncTests
{
    private static readonly CancellationToken CancellationToken = TestContext
        .Current
        .CancellationToken;

    [Fact]
    public async Task SyncGuildCreatesUpdatesAndDeletesThroughApi()
    {
        var existing = new[]
        {
            Existing(1, "help", "Старая справка", false),
            Existing(2, "admin", "Админская команда", false),
            Existing(3, "stale", "Устаревшая команда", false),
        };
        var desired = new[]
        {
            Definition("help", "Новая справка", false),
            Definition("new", "Новая команда", false),
            Definition("admin", "Админская команда", true),
        };
        var guild = DSharpPlusTestFactory.CreateGuild(10, ownerId: 1);
        var client = DSharpPlusTestFactory.CreateClient(guild);
        var gateway = new Mock<IDiscordGatewayService>();
        gateway
            .Setup(service => service.EnsureConnectedAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(client);
        var api = new RecordingGuildCommandApi(existing);
        var sync = new DiscordGuildCommandSync(gateway.Object, api);

        await sync.SyncGuildAsync(10, desired, CancellationToken);

        Assert.Equal(10UL, api.RequestedGuildId!.Value);
        Assert.Equal(["new"], api.Created.Select(command => command.Name));
        Assert.Equal([1UL, 2UL], api.Edits.Select(edit => edit.CommandId));
        Assert.Equal("help", api.Edits[0].Name);
        Assert.Equal("Новая справка", api.Edits[0].Description);
        Assert.Equal("admin", api.Edits[1].Name);
        Assert.NotNull(api.Edits[1].DefaultMemberPermissions);
        Assert.True(
            api.Edits[1].DefaultMemberPermissions!.Value.HasFlag(DiscordPermission.Administrator)
        );
        Assert.Equal([3UL], api.DeletedCommandIds);
        Assert.Same(client, api.DeletedClient);
        Assert.Equal(10UL, api.DeletedGuildId!.Value);
    }

    [Fact]
    public async Task SyncGuildDoesNothingWhenMenuMatches()
    {
        var existing = new[] { Existing(5, "help", "Справка", false) };
        var desired = new[] { Definition("help", "Справка", false) };
        var guild = DSharpPlusTestFactory.CreateGuild(10, ownerId: 1);
        var client = DSharpPlusTestFactory.CreateClient(guild);
        var gateway = new Mock<IDiscordGatewayService>();
        gateway
            .Setup(service => service.EnsureConnectedAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(client);
        var api = new RecordingGuildCommandApi(existing);
        var sync = new DiscordGuildCommandSync(gateway.Object, api);

        await sync.SyncGuildAsync(10, desired, CancellationToken);

        Assert.Empty(api.Created);
        Assert.Empty(api.Edits);
        Assert.Empty(api.DeletedCommandIds);
    }

    [Fact]
    public async Task GuildIdsComeFromConnectedClient()
    {
        var first = DSharpPlusTestFactory.CreateGuild(10, ownerId: 1);
        var second = DSharpPlusTestFactory.CreateGuild(20, ownerId: 1);
        var client = DSharpPlusTestFactory.CreateClient(first, second);
        var gateway = new Mock<IDiscordGatewayService>();
        gateway
            .Setup(service => service.EnsureConnectedAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(client);
        var sync = new DiscordGuildCommandSync(gateway.Object, new RecordingGuildCommandApi([]));

        var guildIds = await sync.GetGuildIdsAsync(CancellationToken);

        Assert.Equal([10UL, 20UL], guildIds.Order());
    }

    [Fact]
    public async Task MissingClientOrGuildThrows()
    {
        var gateway = new Mock<IDiscordGatewayService>();
        gateway
            .Setup(service => service.EnsureConnectedAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((DiscordClient?)null);
        var sync = new DiscordGuildCommandSync(gateway.Object, new RecordingGuildCommandApi([]));
        var desired = new[] { Definition("help", "Справка", false) };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sync.GetGuildIdsAsync(CancellationToken)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sync.SyncGuildAsync(10, desired, CancellationToken)
        );

        var connectedClient = DSharpPlusTestFactory.CreateClient(
            DSharpPlusTestFactory.CreateGuild(20, ownerId: 1)
        );
        gateway
            .Setup(service => service.EnsureConnectedAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(connectedClient);
        sync = new DiscordGuildCommandSync(gateway.Object, new RecordingGuildCommandApi([]));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sync.SyncGuildAsync(10, desired, CancellationToken)
        );
        Assert.Contains("10", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ApiFailureStopsSynchronizationForGuild()
    {
        var guild = DSharpPlusTestFactory.CreateGuild(10, ownerId: 1);
        var client = DSharpPlusTestFactory.CreateClient(guild);
        var gateway = new Mock<IDiscordGatewayService>();
        gateway
            .Setup(service => service.EnsureConnectedAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(client);
        var api = new RecordingGuildCommandApi([])
        {
            GetFailure = new InvalidOperationException("Discord guild недоступна"),
        };
        var sync = new DiscordGuildCommandSync(gateway.Object, api);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sync.SyncGuildAsync(10, [Definition("help", "Справка", false)], CancellationToken)
        );

        Assert.Equal("Discord guild недоступна", exception.Message);
        Assert.Empty(api.Created);
    }

    private static DiscordCommandDefinition Definition(
        string name,
        string description,
        bool isAdmin
    ) =>
        new(
            name,
            description,
            isAdmin,
            [new DiscordCommandOptionDefinition("input", "Аргументы команды", false)]
        );

    private static DiscordApplicationCommand Existing(
        ulong id,
        string name,
        string description,
        bool isAdmin
    )
    {
        DiscordPermissions? permissions = null;
        if (isAdmin)
        {
            var value = DiscordPermissions.None;
            value.Add(DiscordPermission.Administrator);
            permissions = value;
        }

        var command = new DiscordApplicationCommand(
            name,
            description,
            [
                new DiscordApplicationCommandOption(
                    "input",
                    "Аргументы команды",
                    DiscordApplicationCommandOptionType.String,
                    false
                ),
            ],
            defaultMemberPermissions: permissions
        );
        typeof(DiscordApplicationCommand)
            .GetProperty(nameof(DiscordApplicationCommand.Id))!
            .SetValue(command, id);
        return command;
    }

    private sealed class RecordingGuildCommandApi(IReadOnlyList<DiscordApplicationCommand> existing)
        : DiscordGuildCommandSync.IGuildCommandApi
    {
        public ulong? RequestedGuildId { get; private set; }

        public List<DiscordApplicationCommand> Created { get; } = [];

        public List<RecordedEdit> Edits { get; } = [];

        public List<ulong> DeletedCommandIds { get; } = [];

        public DiscordClient? DeletedClient { get; private set; }

        public ulong? DeletedGuildId { get; private set; }

        public Exception? GetFailure { get; init; }

        public Task<IReadOnlyList<DiscordApplicationCommand>> GetApplicationCommandsAsync(
            DiscordGuild guild,
            CancellationToken cancellationToken
        )
        {
            if (GetFailure is not null)
            {
                return Task.FromException<IReadOnlyList<DiscordApplicationCommand>>(GetFailure);
            }

            return Task.FromResult(existing);
        }

        public Task CreateApplicationCommandAsync(
            DiscordGuild guild,
            DiscordApplicationCommand command,
            CancellationToken cancellationToken
        )
        {
            RequestedGuildId ??= (ulong)
                typeof(DiscordGuild).GetProperty(nameof(DiscordGuild.Id))!.GetValue(guild)!;
            Created.Add(command);
            return Task.CompletedTask;
        }

        public Task EditApplicationCommandAsync(
            DiscordGuild guild,
            ulong commandId,
            Action<ApplicationCommandEditModel> edit,
            CancellationToken cancellationToken
        )
        {
            var model = new ApplicationCommandEditModel();
            edit(model);
            Edits.Add(
                new RecordedEdit(
                    commandId,
                    ReadField<Optional<string>>(model, "name").Value,
                    ReadField<Optional<string>>(model, "description").Value,
                    ReadField<Optional<DiscordPermissions?>>(
                        model,
                        "<DefaultMemberPermissions>k__BackingField"
                    ).Value
                )
            );
            return Task.CompletedTask;
        }

        private static T ReadField<T>(ApplicationCommandEditModel model, string fieldName)
        {
            var field = typeof(ApplicationCommandEditModel).GetField(
                fieldName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
            );
            return (T)field!.GetValue(model)!;
        }

        public Task DeleteApplicationCommandAsync(
            DiscordClient client,
            ulong guildId,
            ulong commandId,
            CancellationToken cancellationToken
        )
        {
            DeletedClient = client;
            DeletedGuildId = guildId;
            DeletedCommandIds.Add(commandId);
            return Task.CompletedTask;
        }
    }

    private sealed record RecordedEdit(
        ulong CommandId,
        string? Name,
        string? Description,
        DiscordPermissions? DefaultMemberPermissions
    );
}
