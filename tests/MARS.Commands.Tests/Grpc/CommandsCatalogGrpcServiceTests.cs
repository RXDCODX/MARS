using Grpc.Core;
using MARS.Commands.Api.Grpc;
using MARS.Commands.Application.Services;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Shared.Contracts.Commands.Catalog;
using Moq;
using Entitys = MARS.Commands.Application.Services.Entitys;

namespace MARS.Commands.Tests.Grpc;

public sealed class CommandsCatalogGrpcServiceTests
{
    [Fact]
    public async Task DiscordCatalogReturnsUserCommandsWithoutAdminByDefault()
    {
        var commandService = CreateCommandService();

        var response = await new CommandsCatalogGrpcService(
            commandService.Object
        ).GetDiscordCommands(
            new GetDiscordCommandsRequest { UserId = "42", IsAdmin = false },
            Mock.Of<ServerCallContext>()
        );

        Assert.Equal("1", response.CatalogVersion);
        var command = Assert.Single(response.Commands);
        Assert.Equal("sr", command.Name);
        Assert.Equal("Текущий трек", command.Description);
        Assert.Equal(["track"], command.Aliases);
        Assert.False(command.IsAdmin);
        commandService.Verify(
            service =>
                service.GetUserCommandsInfo(
                    Entitys.Platform.Discord,
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        commandService.Verify(
            service =>
                service.GetAdminCommandsInfo(
                    It.IsAny<Entitys.Platform>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task DiscordCatalogIncludesAdminCommandsWhenRequested()
    {
        var commandService = CreateCommandService();

        var response = await new CommandsCatalogGrpcService(
            commandService.Object
        ).GetDiscordCommands(
            new GetDiscordCommandsRequest { UserId = "42", IsAdmin = true },
            Mock.Of<ServerCallContext>()
        );

        Assert.Equal(["sr", "fumo"], response.Commands.Select(command => command.Name));
        Assert.True(response.Commands[1].IsAdmin);
        commandService.Verify(
            service =>
                service.GetAdminCommandsInfo(
                    Entitys.Platform.Discord,
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    private static Mock<ICommandService> CreateCommandService()
    {
        var commandService = new Mock<ICommandService>();
        commandService
            .Setup(service =>
                service.GetUserCommandsInfo(
                    It.IsAny<Entitys.Platform>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns([new TestCommand("sr", "Текущий трек", false, ["track"])]);
        commandService
            .Setup(service =>
                service.GetAdminCommandsInfo(
                    It.IsAny<Entitys.Platform>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns([new TestCommand("fumo", "Админская команда", true, [])]);

        return commandService;
    }

    private sealed class TestCommand(
        string name,
        string description,
        bool isAdmin,
        string[] aliases
    ) : BaseCommand
    {
        public override string CommandName => name;

        public override string Description => description;

        public override bool IsAdminCommand => isAdmin;

        public override string[] Aliases => aliases;

        public override Task<CommandResult> ExecuteAsync(
            Dictionary<string, object> parameters,
            Entitys.Platform platform = Entitys.Platform.None,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(CommandResult.Ok(string.Empty));
    }
}
