using MARS.Alerts.Application.TwitchRewards._1_RandomReward;
using MARS.Alerts.Application.TwitchRewards.Handlers;
using MARS.Alerts.Application.TwitchRewards.Policies;
using MARS.Alerts.Application.TwitchRewards.Routing;
using MARS.Alerts.Application.TwitchRewards.Services.Validation;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Twitch;
using MARS.Shared.Contracts.Messaging;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using TwitchSendRequest = MARS.Shared.Contracts.Twitch.Control.TwitchChatSendRequest;

namespace MARS.Alerts.Tests;

public class RandomRewardHandlerMaxCostTests
{
    private const int MaxCost = 10000;

    [Fact]
    public async Task Redeem_ExcludesRewardsAboveMaxCost()
    {
        var sent = new List<string>();
        var dispatched = await RedeemAsync(
            [Handler(MaxCost, "Cheap"), Handler(10001, "Pricey")],
            sent
        );

        Assert.NotNull(dispatched);
        Assert.Equal(MaxCost, dispatched.Cost);
        Assert.DoesNotContain(sent, m => m.Contains("Pricey"));
    }

    [Fact]
    public async Task Redeem_OnlyExpensiveRewards_ReportsNoRewards()
    {
        var sent = new List<string>();
        var dispatched = await RedeemAsync([Handler(10001, "Pricey")], sent);

        Assert.Null(dispatched);
        Assert.Contains(sent, m => m.Contains("Нет доступных случайных наград"));
    }

    private static IRewardAlertHandler Handler(int cost, string title)
    {
        var mock = new Mock<IRewardAlertHandler>();
        mock.SetupGet(h => h.RewardCost).Returns(cost);
        mock.Setup(h => h.AlertDisplayName).Returns(title);
        mock.SetupGet(h => h.Activation).Returns(AlwaysActiveRewardPolicy.Instance);
        return mock.Object;
    }

    private static async Task<RewardRedeemedEvent?> RedeemAsync(
        IReadOnlyList<IRewardAlertHandler> handlers,
        List<string> sent
    )
    {
        var serviceProvider = new Mock<IServiceProvider>();
        serviceProvider
            .Setup(sp => sp.GetService(typeof(IEnumerable<IRewardAlertHandler>)))
            .Returns(handlers);

        var twitch = new Mock<ITwitchApi>();
        twitch
            .Setup(api =>
                api.SendChatMessageAsync(
                    It.IsAny<TwitchSendRequest>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<TwitchSendRequest, CancellationToken>((req, _) => sent.Add(req.Message))
            .ReturnsAsync(true);
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.Twitch).Returns(twitch.Object);

        var manager = new Mock<IRewardEventManager>();
        RewardRedeemedEvent? dispatched = null;
        manager
            .Setup(m =>
                m.HandleRewardRedeemedAsync(
                    It.IsAny<RewardRedeemedEvent>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<RewardRedeemedEvent, CancellationToken>((e, _) => dispatched = e)
            .Returns(Task.CompletedTask);

        var handler = new RandomRewardHandler(
            NullLogger<RandomRewardHandler>.Instance,
            serviceProvider.Object,
            grpc.Object,
            Mock.Of<ITwitchEventValidationService>(),
            Mock.Of<IHostApplicationLifetime>(),
            manager.Object
        );

        await handler.HandleAsync(
            new RewardRedeemedEvent
            {
                Cost = 1,
                UserId = "u",
                UserName = "u",
            },
            CancellationToken.None
        );

        return dispatched;
    }
}
