using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Domain.Entities.Interfaces;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Infrastructure.Services.Rewards;
using MARS.Twitch.Infrastructure.Services.Validation;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Client.Interfaces;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Мини-игры, запускаемые наградами канала.
///
/// Игра одна: вторая награда во время игры либо добавляет участника (если игра
/// это умеет), либо получает отказ. Проверяется именно это решение — иначе
/// зритель, оплативший награду, не получил бы ничего.
/// </summary>
public class MiniGamesManagerTests
{
    [Fact]
    public async Task RedemptionStartsGame()
    {
        var game = new StubGame(cost: 100);
        var activity = new Mock<IBusinessActivityLogger>();
        var manager = Create(game, businessActivity: activity.Object);

        await InvokeRedemptionAsync(manager, cost: 100);

        Assert.Equal(1, game.Starts);
        Assert.True(game.IsGameRunning);
        activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "twitch-minigame"
                        && entry.Action == "game-started"
                        && entry.SubjectId == "stub"
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task UnknownCostIsIgnored()
    {
        var game = new StubGame(cost: 100);
        var manager = Create(game);

        await InvokeRedemptionAsync(manager, cost: 999);

        Assert.Equal(0, game.Starts);
    }

    /// <summary>
    /// Игра, умеющая принимать участников, получает нового игрока, а не отказ:
    /// награда уже оплачена.
    /// </summary>
    [Fact]
    public async Task ReusableRewardAddsPlayerToRunningGame()
    {
        var game = new StubGame(cost: 100) { IsReuseRewardForAddMechanic = true };
        var manager = Create(game);
        await InvokeRedemptionAsync(manager, cost: 100);

        await InvokeRedemptionAsync(manager, cost: 100);

        Assert.Equal(1, game.Starts);
        Assert.Equal(1, game.RedeemCalls);
    }

    [Fact]
    public async Task NonReusableRewardIsRefusedWhileGameRuns()
    {
        var game = new StubGame(cost: 100);
        var client = new Mock<ITwitchClient>();
        var activity = new Mock<IBusinessActivityLogger>();
        var manager = Create(game, client.Object, activity.Object);
        await InvokeRedemptionAsync(manager, cost: 100);

        await InvokeRedemptionAsync(manager, cost: 100);

        Assert.Equal(1, game.Starts);
        Assert.Equal(0, game.RedeemCalls);
        activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "twitch-minigame"
                        && entry.Action == "game-rejected"
                        && entry.Outcome == BusinessActivityOutcome.Rejected
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task CompletedGameIsRemovedBeforeNextRedemption()
    {
        var game = new StubGame(cost: 100);
        var manager = Create(game);
        await InvokeRedemptionAsync(manager, cost: 100);

        game.IsGameRunning = false;
        await InvokeRedemptionAsync(manager, cost: 100);

        Assert.Equal(2, game.Starts);
    }

    [Fact]
    public async Task InactiveServiceIgnoresRedemption()
    {
        var game = new StubGame(cost: 100);
        var manager = new MiniGamesManager(
            [game],
            new TestLifetime(),
            Mock.Of<ITwitchClient>(),
            OfflineEventSub.Create(),
            PassingValidationService.Rejecting("Сервис временно неактивен"),
            Mock.Of<IBusinessActivityLogger>()
        )
        {
            IsServiceActive = false,
        };

        await InvokeRedemptionAsync(manager, cost: 100);

        Assert.Equal(0, game.Starts);
    }

    [Fact]
    public async Task CancellingStopsRunningGameOnly()
    {
        var running = new StubGame(cost: 100);
        var idle = new StubGame(cost: 200);
        var manager = Create([running, idle]);
        await InvokeRedemptionAsync(manager, cost: 100);

        await manager.CancelAllGamesAsync();

        Assert.Equal(1, running.Cancels);
        Assert.Equal(0, idle.Cancels);
    }

    [Fact]
    public async Task ChatMessageReachesRunningGame()
    {
        var game = new StubGame(cost: 100);
        var manager = Create(game);
        await InvokeRedemptionAsync(manager, cost: 100);

        await InvokeMessageAsync(manager, "игра");

        Assert.Equal(["игра"], game.Messages);
    }

    [Fact]
    public async Task ChatMessageOfInactiveServiceIsIgnored()
    {
        var game = new StubGame(cost: 100);
        var manager = Create(game);
        manager.IsServiceActive = false;

        await InvokeMessageAsync(manager, "игра");

        Assert.Empty(game.Messages);
    }

    [Fact]
    public async Task StartAndStopHookUpEventSub()
    {
        var manager = Create(new StubGame(cost: 100));

        await manager.StartAsync(TestContext.Current.CancellationToken);
        await manager.StopAsync(TestContext.Current.CancellationToken);
    }

    private static MiniGamesManager Create(
        ITwitchMiniGame game,
        ITwitchClient? client = null,
        IBusinessActivityLogger? businessActivity = null
    ) => Create([game], client, businessActivity);

    private static MiniGamesManager Create(
        IEnumerable<ITwitchMiniGame> games,
        ITwitchClient? client = null,
        IBusinessActivityLogger? businessActivity = null
    ) =>
        new(
            games,
            new TestLifetime(),
            client ?? Mock.Of<ITwitchClient>(),
            OfflineEventSub.Create(),
            PassingValidationService.Instance,
            businessActivity ?? Mock.Of<IBusinessActivityLogger>()
        );

    /// <summary>
    /// Обработчик награды приватный и подписан на событие EventSub, поэтому он
    /// вызывается напрямую — так же, как его зовёт Twitch.
    /// </summary>
    private static async Task InvokeRedemptionAsync(MiniGamesManager manager, int cost)
    {
        var method = typeof(MiniGamesManager).GetMethod(
            "WsClientOnChannelPointsCustomRewardRedemptionAdd",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
        )!;

        var task = (Task)method.Invoke(manager, [null, Redemption(cost)])!;
        await task;
    }

    private static async Task InvokeMessageAsync(MiniGamesManager manager, string message)
    {
        var method = typeof(MiniGamesManager).GetMethod(
            "ClientOnMessageReceived",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
        )!;

        var task = (Task)method.Invoke(manager, [null, PassingValidationService.Message(message)])!;
        await task;
    }

    private static TwitchLib.EventSub.Core.EventArgs.Channel.ChannelPointsCustomRewardRedemptionArgs Redemption(
        int cost
    ) =>
        new()
        {
            Payload =
                new TwitchLib.EventSub.Core.Models.EventSubNotificationPayload<TwitchLib.EventSub.Core.SubscriptionTypes.Channel.ChannelPointsCustomRewardRedemption>
                {
                    Event =
                        new TwitchLib.EventSub.Core.SubscriptionTypes.Channel.ChannelPointsCustomRewardRedemption
                        {
                            UserId = "123456789",
                            UserLogin = "pyro",
                            UserName = "pyro",
                            Reward =
                                new TwitchLib.EventSub.Core.Models.ChannelPoints.RedemptionReward
                                {
                                    Cost = cost,
                                    Id = "reward",
                                },
                        },
                },
        };

    private sealed class StubGame(int cost) : ITwitchMiniGame
    {
        public bool IsReuseRewardForAddMechanic { get; set; }

        public bool IsGameRunning { get; set; }

        public string Name => "stub";

        public int Starts { get; private set; }

        public int Cancels { get; private set; }

        public int RedeemCalls { get; private set; }

        public List<string> Messages { get; } = [];

        public int GetGameCost() => cost;

        public Task GameStart(
            string userName,
            string userId,
            CancellationToken cancellationToken = default
        )
        {
            Starts++;

            return Task.CompletedTask;
        }

        public Task CancelAsync()
        {
            Cancels++;

            return Task.CompletedTask;
        }

        public Task OnChatMessage(string userName, string userId, string message)
        {
            Messages.Add(message);

            return Task.CompletedTask;
        }

        public Task<bool> OnRewardRedemption(string userName, string userId, int cost)
        {
            RedeemCalls++;

            return Task.FromResult(true);
        }
    }
}
