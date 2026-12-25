using MARS.Commands.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.CommandForwarder;
using MARS.Discord.Infrastructure.Services.Interaction;
using MARS.Shared.Constants.Discord;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wolverine;

namespace MARS.Discord.Tests.Services.Interaction;

public sealed class DiscordSlashCommandHandlerTests
{
    private static readonly CancellationToken CancellationToken = TestContext
        .Current
        .CancellationToken;

    [Fact]
    public async Task GuildAdministratorGetsAdminFlagAndCorrelation()
    {
        CommandExecuteRequestedEvent? published = null;
        var bus = new Mock<IMessageBus>();
        bus.Setup(instance =>
                instance.PublishAsync(
                    It.IsAny<CommandExecuteRequestedEvent>(),
                    It.IsAny<DeliveryOptions>()
                )
            )
            .Callback<object, DeliveryOptions>(
                (message, _) => published = (CommandExecuteRequestedEvent)message
            )
            .Returns(ValueTask.CompletedTask);
        var (handler, registry) = CreateHandler(bus);
        var session = new Mock<IDiscordInteractionSession>();
        var invocation = Invocation(
            "whitelist",
            "input-1",
            isDirectMessage: false,
            isAdministrator: true
        );

        await handler.HandleAsync(invocation, session.Object, CancellationToken);

        session.Verify(instance => instance.DeferAsync(CancellationToken), Times.Once);
        Assert.NotNull(published);
        Assert.Equal(CommandPlatform.Discord, published!.Platform);
        Assert.Equal("whitelist", published.CommandName);
        Assert.Equal("input-1", published.Input);
        Assert.True(published.IsAdmin);
        Assert.Equal("42", published.ReplyTo);
        Assert.Equal(string.Empty, published.SourceMessageId);
        Assert.False(string.IsNullOrWhiteSpace(published.InteractionCorrelationId));
        Assert.True(registry.TryGet(published.InteractionCorrelationId, out var found));
        Assert.Same(session.Object, found);
    }

    [Fact]
    public async Task NonAdminGuildMemberDoesNotGetAdminFlag()
    {
        var bus = CaptureBus(out var getPublished);
        var (handler, _) = CreateHandler(bus);

        await handler.HandleAsync(
            Invocation("whitelist", string.Empty, isDirectMessage: false, isAdministrator: false),
            Mock.Of<IDiscordInteractionSession>(),
            CancellationToken
        );

        var published = getPublished();
        Assert.NotNull(published);
        Assert.False(published!.IsAdmin);
    }

    [Fact]
    public async Task DirectMessageNeverGetsAdminFlag()
    {
        var bus = CaptureBus(out var getPublished);
        var (handler, _) = CreateHandler(bus);

        await handler.HandleAsync(
            Invocation("whitelist", string.Empty, isDirectMessage: true, isAdministrator: true),
            Mock.Of<IDiscordInteractionSession>(),
            CancellationToken
        );

        var published = getPublished();
        Assert.NotNull(published);
        Assert.False(published!.IsAdmin);
    }

    [Fact]
    public async Task PlayIsIgnoredBySlashHandler()
    {
        var bus = new Mock<IMessageBus>(MockBehavior.Strict);
        var (handler, _) = CreateHandler(bus);
        var session = new Mock<IDiscordInteractionSession>();

        await handler.HandleAsync(
            Invocation("play", "track", isDirectMessage: false, isAdministrator: false),
            session.Object,
            CancellationToken
        );

        session.VerifyNoOtherCalls();
        bus.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task DeferFailureDoesNotPublishAndDoesNotThrow()
    {
        var bus = new Mock<IMessageBus>(MockBehavior.Strict);
        var (handler, _) = CreateHandler(bus);
        var session = new Mock<IDiscordInteractionSession>();
        session
            .Setup(instance => instance.DeferAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("interaction expired"));

        await handler.HandleAsync(
            Invocation("help", string.Empty, isDirectMessage: false, isAdministrator: false),
            session.Object,
            CancellationToken
        );

        bus.VerifyNoOtherCalls();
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
        var (handler, registry) = CreateHandler(bus);
        var session = new Mock<IDiscordInteractionSession>();
        string? errorText = null;
        session
            .Setup(instance =>
                instance.EditOriginalResponseAsync(
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<string, CancellationToken>((text, _) => errorText = text)
            .Returns(Task.CompletedTask);

        await handler.HandleAsync(
            Invocation("help", string.Empty, isDirectMessage: false, isAdministrator: false),
            session.Object,
            CancellationToken
        );

        Assert.Equal(DiscordInteractionConstants.PublishFailedText, errorText);
        Assert.NotNull(attempted);
        Assert.False(registry.TryGet(attempted!.InteractionCorrelationId, out _));
    }

    private static Mock<IMessageBus> CaptureBus(
        out Func<CommandExecuteRequestedEvent?> getPublished
    )
    {
        CommandExecuteRequestedEvent? published = null;
        getPublished = () => published;
        var bus = new Mock<IMessageBus>();
        bus.Setup(instance =>
                instance.PublishAsync(
                    It.IsAny<CommandExecuteRequestedEvent>(),
                    It.IsAny<DeliveryOptions>()
                )
            )
            .Callback<object, DeliveryOptions>(
                (message, _) => published = (CommandExecuteRequestedEvent)message
            )
            .Returns(ValueTask.CompletedTask);

        return bus;
    }

    private static (
        DiscordSlashCommandHandler Handler,
        IDiscordInteractionRegistry Registry
    ) CreateHandler(Mock<IMessageBus> bus)
    {
        var services = new ServiceCollection();
        services.AddSingleton(bus.Object);
        var provider = services.BuildServiceProvider();
        var registry = new DiscordInteractionRegistry(new ManualTimerTimeProvider());
        var handler = new DiscordSlashCommandHandler(
            registry,
            provider.GetRequiredService<IServiceScopeFactory>(),
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<DiscordSlashCommandHandler>.Instance
        );

        return (handler, registry);
    }

    private static DiscordSlashCommandInvocation Invocation(
        string commandName,
        string input,
        bool isDirectMessage,
        bool isAdministrator
    ) => new(commandName, input, isDirectMessage, isAdministrator, 99, "user", "User", 42);
}
