using Grpc.Core;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Twitch;
using MARS.Twitch.Models;
using Moq;
using Entitys = MARS.Commands.Application.Services.Entitys;

namespace MARS.Commands.Tests.Commands;

public class GameCommandTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void CommandIsAdminAndAvailableOnTwitchTelegramAndApi()
    {
        var command = CreateCommand(new Mock<ITwitchApi>());

        Assert.Equal("game", command.CommandName);
        Assert.True(command.IsAdminCommand);
        Assert.True(command.IsAvailableOnPlatform(Entitys.Platform.Twitch));
        Assert.True(command.IsAvailableOnPlatform(Entitys.Platform.Telegram));
        Assert.True(command.IsAvailableOnPlatform(Entitys.Platform.Api));
        Assert.False(command.IsAvailableOnPlatform(Entitys.Platform.Discord));
        Assert.False(command.IsAvailableOnPlatform(Entitys.Platform.Vk));
    }

    [Fact]
    public async Task NoArgumentsShowsCurrentCategory()
    {
        var api = new Mock<ITwitchApi>();
        api.Setup(client => client.GetStreamGameAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync("Tekken 8");

        var result = await CreateCommand(api).ExecuteAsync([], cancellationToken: Token);

        Assert.True(result.Success);
        Assert.Equal("Текущая категория: Tekken 8", result.Text);
    }

    [Fact]
    public async Task NoArgumentsWithoutCategoryReportsEmptyCategory()
    {
        var api = new Mock<ITwitchApi>();
        api.Setup(client => client.GetStreamGameAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((string?)null);

        var result = await CreateCommand(api).ExecuteAsync([], cancellationToken: Token);

        Assert.True(result.Success);
        Assert.Equal("Категория трансляции не задана.", result.Text);
    }

    [Fact]
    public async Task ExactMatchChangesCategoryToCanonicalName()
    {
        var api = new Mock<ITwitchApi>();
        api.Setup(client => client.ChangeStreamGameAsync("tekken 8", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StreamGameChangeResult(true, "Tekken 8", [], false));

        var result = await CreateCommand(api)
            .ExecuteAsync(
                new Dictionary<string, object> { ["название_категории"] = "tekken 8" },
                cancellationToken: Token
            );

        Assert.True(result.Success);
        Assert.Equal("Категория трансляции изменена: Tekken 8", result.Text);
    }

    [Fact]
    public async Task SimilarCategoriesAreShownInOneLineUpToFive()
    {
        var api = new Mock<ITwitchApi>();
        api.Setup(client => client.ChangeStreamGameAsync("mine", It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new StreamGameChangeResult(
                    false,
                    null,
                    [
                        "Minecraft",
                        "Minecraft Dungeons",
                        "Minecraft Legends",
                        "Mine",
                        "Miner",
                        "Лишний",
                    ],
                    false
                )
            );

        var result = await CreateCommand(api)
            .ExecuteAsync(
                new Dictionary<string, object> { ["название_категории"] = "mine" },
                cancellationToken: Token
            );

        Assert.True(result.Success);
        Assert.Equal(
            "Точного совпадения нет. Похожие категории: Minecraft, Minecraft Dungeons, Minecraft Legends, Mine, Miner",
            result.Text
        );
    }

    [Fact]
    public async Task UnknownCategoryIsReportedAsNotFound()
    {
        var api = new Mock<ITwitchApi>();
        api.Setup(client => client.ChangeStreamGameAsync("Dota", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StreamGameChangeResult(false, null, [], false));

        var result = await CreateCommand(api)
            .ExecuteAsync(
                new Dictionary<string, object> { ["название_категории"] = "Dota" },
                cancellationToken: Token
            );

        Assert.True(result.Success);
        Assert.Equal("Категория не найдена: Dota", result.Text);
    }

    [Fact]
    public async Task TechnicalFailureIsReportedAsTargetUnreachable()
    {
        var api = new Mock<ITwitchApi>();
        api.Setup(client => client.ChangeStreamGameAsync("Tekken 8", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StreamGameChangeResult(false, null, [], true));

        var result = await CreateCommand(api)
            .ExecuteAsync(
                new Dictionary<string, object> { ["название_категории"] = "Tekken 8" },
                cancellationToken: Token
            );

        Assert.False(result.Success);
        Assert.Equal(CommandErrorCode.TargetUnreachable, result.ErrorCode);
        Assert.Equal("Не удалось изменить категорию трансляции.", result.Text);
    }

    [Fact]
    public async Task RpcErrorIsReportedAsTargetUnreachable()
    {
        var api = new Mock<ITwitchApi>();
        api.Setup(client => client.GetStreamGameAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "Twitch недоступен")));

        var result = await CreateCommand(api).ExecuteAsync([], cancellationToken: Token);

        Assert.False(result.Success);
        Assert.Equal(CommandErrorCode.TargetUnreachable, result.ErrorCode);
    }

    private static GameCommand CreateCommand(Mock<ITwitchApi> api)
    {
        var client = new Mock<IMarsGrpcClient>();
        client.SetupGet(grpcClient => grpcClient.Twitch).Returns(api.Object);
        return new GameCommand(client.Object);
    }
}
