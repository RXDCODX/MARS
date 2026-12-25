using MARS.Discord.Application.Configuration;
using MARS.Discord.Application.Models;
using MARS.Discord.Infrastructure.Services.CommandMenu;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.CommandsCatalog;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Contracts = MARS.Shared.Contracts.Commands.Catalog;

namespace MARS.Discord.Tests.Services.CommandMenu;

public sealed class DiscordCommandMenuPublisherTests
{
    private static readonly CancellationToken CancellationToken = TestContext
        .Current
        .CancellationToken;

    [Fact]
    public async Task EmptyTokenSkipsPublication()
    {
        var catalog = new Mock<ICommandsCatalogApi>();
        var sync = new FakeGuildCommandSync([1]);
        var publisher = CreatePublisher(catalog, sync, new DiscordConfiguration());

        await publisher.PublishAsync(CancellationToken);

        catalog.VerifyNoOtherCalls();
        Assert.Empty(sync.Calls);
    }

    [Fact]
    public async Task EmptyCatalogIsErrorAndDoesNotTouchGuilds()
    {
        var catalogApi = new Mock<ICommandsCatalogApi>();
        catalogApi
            .Setup(api =>
                api.GetDiscordCommandsAsync(
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<IReadOnlyList<string>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(new Contracts.DiscordCommandsResponse());
        var sync = new FakeGuildCommandSync([1]);

        var publisher = CreatePublisher(catalogApi, sync);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            publisher.PublishAsync(CancellationToken)
        );
        Assert.Empty(sync.Calls);
    }

    [Fact]
    public async Task PublishesMenuToEveryGuildAndLogsRejected()
    {
        var catalog = CreateCatalogApi(
            Command("help", "Справка по командам"),
            Command("bad name", "Некорректное имя"),
            Command("whitelist", "Пользователи PyroAlerts", isAdmin: true)
        );
        var sync = new FakeGuildCommandSync([10, 20]);
        var logger = new RecordingLogger<DiscordCommandMenuPublisher>();
        var publisher = CreatePublisher(catalog, sync, logger: logger);

        await publisher.PublishAsync(CancellationToken);

        Assert.Equal([10UL, 20UL], sync.Calls.Select(call => call.GuildId));
        Assert.All(
            sync.Calls,
            call =>
            {
                Assert.Equal(
                    ["play", "help", "whitelist"],
                    call.Commands.Select(command => command.Name)
                );
                Assert.True(call.Commands[2].IsAdmin);
            }
        );
        Assert.Contains(
            logger.Entries,
            entry =>
                entry.Level == LogLevel.Warning
                && entry.Message.Contains("bad name", StringComparison.Ordinal)
        );
        catalog.Verify(
            api =>
                api.GetDiscordCommandsAsync(
                    "0",
                    true,
                    It.IsAny<IReadOnlyList<string>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task DuplicateAndBadEntriesAreRejectedWithoutCancellingPublication()
    {
        var catalog = CreateCatalogApi(
            Command("help", "Справка по командам"),
            Command("Help", "Дубль справки"),
            Command("empty", "  "),
            Command("whitelist", "Пользователи PyroAlerts", isAdmin: true)
        );
        var sync = new FakeGuildCommandSync([10]);
        var logger = new RecordingLogger<DiscordCommandMenuPublisher>();
        var publisher = CreatePublisher(catalog, sync, logger: logger);

        await publisher.PublishAsync(CancellationToken);

        var call = Assert.Single(sync.Calls);
        Assert.Equal(["play", "help", "whitelist"], call.Commands.Select(command => command.Name));
        Assert.Contains(
            logger.Entries,
            entry =>
                entry.Level == LogLevel.Warning
                && entry.Message.Contains("повтор имени", StringComparison.Ordinal)
                && entry.Message.Contains("описание", StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task OneGuildFailureStillSyncsOthersAndThrows()
    {
        var catalog = CreateCatalogApi(Command("help", "Справка по командам"));
        var sync = new FakeGuildCommandSync([10, 20], failingGuildId: 10);
        var logger = new RecordingLogger<DiscordCommandMenuPublisher>();
        var publisher = CreatePublisher(catalog, sync, logger: logger);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            publisher.PublishAsync(CancellationToken)
        );

        Assert.Contains("1", exception.Message, StringComparison.Ordinal);
        Assert.Equal([10UL, 20UL], sync.Calls.Select(call => call.GuildId));
        Assert.Contains(
            logger.Entries,
            entry =>
                entry.Level == LogLevel.Warning
                && entry.Message.Contains("10", StringComparison.Ordinal)
        );
    }

    private static Mock<ICommandsCatalogApi> CreateCatalogApi(
        params Contracts.DiscordCommand[] commands
    )
    {
        var response = new Contracts.DiscordCommandsResponse();
        response.Commands.AddRange(commands);
        var catalog = new Mock<ICommandsCatalogApi>();
        catalog
            .Setup(api =>
                api.GetDiscordCommandsAsync(
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<IReadOnlyList<string>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(response);

        return catalog;
    }

    private static DiscordCommandMenuPublisher CreatePublisher(
        Mock<ICommandsCatalogApi> catalog,
        FakeGuildCommandSync sync,
        DiscordConfiguration? configuration = null,
        RecordingLogger<DiscordCommandMenuPublisher>? logger = null
    )
    {
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.CommandsCatalog).Returns(catalog.Object);

        return new DiscordCommandMenuPublisher(
            grpc.Object,
            sync,
            Options.Create(configuration ?? new DiscordConfiguration { Token = "discord-token" }),
            logger ?? new RecordingLogger<DiscordCommandMenuPublisher>()
        );
    }

    private static Contracts.DiscordCommand Command(
        string name,
        string description,
        bool isAdmin = false
    ) =>
        new()
        {
            Name = name,
            Description = description,
            IsAdmin = isAdmin,
        };

    private sealed class FakeGuildCommandSync(
        IReadOnlyList<ulong> guildIds,
        ulong? failingGuildId = null
    ) : IDiscordGuildCommandSync
    {
        public List<(
            ulong GuildId,
            IReadOnlyList<DiscordCommandDefinition> Commands
        )> Calls { get; } = [];

        public Task<IReadOnlyList<ulong>> GetGuildIdsAsync(CancellationToken cancellationToken) =>
            Task.FromResult(guildIds);

        public Task SyncGuildAsync(
            ulong guildId,
            IReadOnlyList<DiscordCommandDefinition> desired,
            CancellationToken cancellationToken
        )
        {
            Calls.Add((guildId, desired));

            if (failingGuildId == guildId)
            {
                throw new InvalidOperationException("Discord guild недоступна");
            }

            return Task.CompletedTask;
        }
    }
}
