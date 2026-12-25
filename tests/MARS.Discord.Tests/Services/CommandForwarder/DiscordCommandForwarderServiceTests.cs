using DSharpPlus.Entities;
using MARS.Commands.Models;
using MARS.Discord.Application.Configuration;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.CommandForwarder;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.Interaction;
using MARS.Discord.Infrastructure.Services.PlayRequest;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Constants.Discord;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Wolverine;

namespace MARS.Discord.Tests.Services.CommandForwarder;

public sealed class DiscordCommandForwarderServiceTests
{
    private static readonly CancellationToken CancellationToken = TestContext
        .Current
        .CancellationToken;

    [Fact]
    public async Task GuildAdministratorSlashGetsAdminFlagAndInput()
    {
        var bus = new Mock<IMessageBus>();
        CommandExecuteRequestedEvent? published = null;
        SetupPublish(bus, message => published = message);
        var (forwarder, _) = CreateForwarder(bus);
        var memberId = 99UL;
        var guildId = 10UL;
        var guild = DSharpPlusTestFactory.CreateGuild(guildId, ownerId: memberId);
        var client = DSharpPlusTestFactory.CreateClient(guild);
        var member = DSharpPlusTestFactory.CreateMember(
            memberId,
            guildId,
            client,
            "admin",
            nickname: "Admin Nick"
        );
        var interaction = DSharpPlusTestFactory.CreateInteraction(
            "whitelist",
            "input-1",
            guildId,
            42,
            member,
            client
        );
        var session = new FakeInteractionSession();

        await forwarder.HandleInteractionAsync(interaction, _ => session, CancellationToken);

        Assert.Equal(1, session.DeferCalls);
        Assert.NotNull(published);
        Assert.Equal(CommandPlatform.Discord, published!.Platform);
        Assert.Equal("whitelist", published.CommandName);
        Assert.Equal("input-1", published.Input);
        Assert.True(published.IsAdmin);
        Assert.Equal("99", published.UserId);
        Assert.Equal("Admin Nick", published.DisplayName);
        Assert.Equal("42", published.ReplyTo);
        Assert.Equal(string.Empty, published.SourceMessageId);
        Assert.False(string.IsNullOrWhiteSpace(published.InteractionCorrelationId));
    }

    [Fact]
    public async Task GuildMemberWithoutAdministratorGetsNoAdminFlag()
    {
        var bus = new Mock<IMessageBus>();
        CommandExecuteRequestedEvent? published = null;
        SetupPublish(bus, message => published = message);
        var (forwarder, _) = CreateForwarder(bus);
        var guild = DSharpPlusTestFactory.CreateGuild(10, ownerId: 1);
        var client = DSharpPlusTestFactory.CreateClient(guild);
        var member = DSharpPlusTestFactory.CreateMember(99, 10, client, "member", "Member");
        var interaction = DSharpPlusTestFactory.CreateInteraction(
            "ffd",
            "jin 2+3",
            10,
            42,
            member,
            client
        );

        await forwarder.HandleInteractionAsync(
            interaction,
            _ => new FakeInteractionSession(),
            CancellationToken
        );

        Assert.NotNull(published);
        Assert.False(published!.IsAdmin);
        Assert.Equal("jin 2+3", published.Input);
        Assert.Equal("Member", published.DisplayName);
    }

    [Fact]
    public async Task DirectMessageNeverGetsAdminFlagAndUsesGlobalName()
    {
        var bus = new Mock<IMessageBus>();
        CommandExecuteRequestedEvent? published = null;
        SetupPublish(bus, message => published = message);
        var (forwarder, _) = CreateForwarder(bus);
        var user = DSharpPlusTestFactory.CreateUser(99, "username", "Global Name");
        var interaction = DSharpPlusTestFactory.CreateInteraction(
            "ffd",
            string.Empty,
            guildId: null,
            42,
            user
        );

        await forwarder.HandleInteractionAsync(
            interaction,
            _ => new FakeInteractionSession(),
            CancellationToken
        );

        Assert.NotNull(published);
        Assert.False(published!.IsAdmin);
        Assert.Equal("Global Name", published.DisplayName);
        Assert.False(string.IsNullOrWhiteSpace(published.InteractionCorrelationId));
    }

    [Fact]
    public async Task PlayInteractionIsNotIntercepted()
    {
        var bus = new Mock<IMessageBus>(MockBehavior.Strict);
        var (forwarder, _) = CreateForwarder(bus);
        var user = DSharpPlusTestFactory.CreateUser(99, "user");
        var interaction = DSharpPlusTestFactory.CreateInteraction(
            "play",
            "track",
            guildId: null,
            42,
            user
        );
        var sessionsCreated = 0;

        await forwarder.HandleInteractionAsync(
            interaction,
            _ =>
            {
                sessionsCreated++;
                return new FakeInteractionSession();
            },
            CancellationToken
        );

        Assert.Equal(0, sessionsCreated);
        bus.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UnavailableInteractionIsIgnoredWithoutPublish()
    {
        var bus = new Mock<IMessageBus>(MockBehavior.Strict);
        var (forwarder, _) = CreateForwarder(bus);
        var user = DSharpPlusTestFactory.CreateUser(99, "user");
        var wrongType = DSharpPlusTestFactory.CreateInteraction(
            "help",
            string.Empty,
            guildId: null,
            42,
            user,
            type: DiscordInteractionType.Component
        );
        var sessionsCreated = 0;

        await forwarder.HandleInteractionAsync(
            null,
            _ =>
            {
                sessionsCreated++;
                return new FakeInteractionSession();
            },
            CancellationToken
        );
        await forwarder.HandleInteractionAsync(
            wrongType,
            _ =>
            {
                sessionsCreated++;
                return new FakeInteractionSession();
            },
            CancellationToken
        );

        Assert.Equal(0, sessionsCreated);
        bus.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task DeferFailureDoesNotPublishAndFinishesWithError()
    {
        var bus = new Mock<IMessageBus>(MockBehavior.Strict);
        var (forwarder, _) = CreateForwarder(bus);
        var user = DSharpPlusTestFactory.CreateUser(99, "user");
        var interaction = DSharpPlusTestFactory.CreateInteraction(
            "help",
            string.Empty,
            guildId: null,
            42,
            user
        );
        var session = new FakeInteractionSession
        {
            DeferFailure = new InvalidOperationException(
                "interaction expired: token interaction-secret-token"
            ),
        };

        await forwarder.HandleInteractionAsync(interaction, _ => session, CancellationToken);

        bus.VerifyNoOtherCalls();
        Assert.Contains(DiscordInteractionConstants.PublishFailedText, session.EditedTexts);
    }

    [Fact]
    public async Task PublishFailureRemovesCorrelationAndCompletesInteractionWithError()
    {
        CommandExecuteRequestedEvent? attempted = null;
        var bus = new Mock<IMessageBus>();
        bus.Setup(instance =>
                instance.PublishAsync(
                    It.IsAny<CommandExecuteRequestedEvent>(),
                    It.IsAny<DeliveryOptions>()
                )
            )
            .Callback<object, DeliveryOptions>(
                (message, _) => attempted = (CommandExecuteRequestedEvent)message
            )
            .ThrowsAsync(new InvalidOperationException("broker down"));
        var (forwarder, registry) = CreateForwarder(bus);
        var user = DSharpPlusTestFactory.CreateUser(99, "user");
        var interaction = DSharpPlusTestFactory.CreateInteraction(
            "help",
            string.Empty,
            guildId: null,
            42,
            user
        );
        var session = new FakeInteractionSession();

        await forwarder.HandleInteractionAsync(interaction, _ => session, CancellationToken);

        Assert.NotNull(attempted);
        Assert.False(registry.TryGet(attempted!.InteractionCorrelationId, out _));
        Assert.Contains(DiscordInteractionConstants.PublishFailedText, session.EditedTexts);
    }

    private static void SetupPublish(
        Mock<IMessageBus> bus,
        Action<CommandExecuteRequestedEvent> onPublished
    )
    {
        bus.Setup(instance =>
                instance.PublishAsync(
                    It.IsAny<CommandExecuteRequestedEvent>(),
                    It.IsAny<DeliveryOptions>()
                )
            )
            .Callback<object, DeliveryOptions>(
                (message, _) => onPublished((CommandExecuteRequestedEvent)message)
            )
            .Returns(ValueTask.CompletedTask);
    }

    private static (
        DiscordCommandForwarderService Service,
        DiscordInteractionRegistry Registry
    ) CreateForwarder(Mock<IMessageBus> bus)
    {
        var services = new ServiceCollection();
        services.AddSingleton(bus.Object);
        var provider = services.BuildServiceProvider();
        var gateway = new Mock<IDiscordGatewayService>();
        var registry = new DiscordInteractionRegistry(new ManualTimerTimeProvider());
        var slashHandler = new DiscordSlashCommandHandler(
            registry,
            provider.GetRequiredService<IServiceScopeFactory>(),
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<DiscordSlashCommandHandler>.Instance
        );
        var resolver = new Mock<IYouTubeResolver>();
        var playRequestService = new DiscordPlayRequestService(
            gateway.Object,
            resolver.Object,
            new DiscordPlayAudioCacheService(
                resolver.Object,
                NullLogger<DiscordPlayAudioCacheService>.Instance
            ),
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<DiscordPlayRequestService>.Instance
        );
        var service = new DiscordCommandForwarderService(
            gateway.Object,
            Options.Create(new DiscordConfiguration()),
            playRequestService,
            slashHandler,
            provider.GetRequiredService<IServiceScopeFactory>(),
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<DiscordCommandForwarderService>.Instance
        );

        return (service, registry);
    }

    private sealed class FakeInteractionSession : IDiscordInteractionSession
    {
        public int DeferCalls { get; private set; }

        public Exception? DeferFailure { get; init; }

        public List<string> EditedTexts { get; } = [];

        public Task DeferAsync(CancellationToken cancellationToken)
        {
            DeferCalls++;
            return DeferFailure is null ? Task.CompletedTask : Task.FromException(DeferFailure);
        }

        public Task EditOriginalResponseAsync(string text, CancellationToken cancellationToken)
        {
            EditedTexts.Add(text);
            return Task.CompletedTask;
        }

        public Task CreateFollowupFileAsync(
            Stream content,
            string fileName,
            string? caption,
            CancellationToken cancellationToken
        ) => Task.CompletedTask;
    }
}
