using MARS.Twitch.Infrastructure.Services.Rewards;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Возврат ожидающих погашений: фильтр по пользователю, пагинация,
/// пачки не больше 50, сумма только по отменённым и изоляция сбоя одной награды.
/// </summary>
public class PendingRedemptionRefunderTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RefundCancelsOnlyRedemptionsOfRequestedUser()
    {
        var api = new FakeRedemptionApi
        {
            Rewards = [new RewardRef("reward-1")],
            OnGetRedemptions = (_, _) =>
                new RedemptionPage(
                    [
                        new RedemptionRef("r1", "user-1", 10),
                        new RedemptionRef("r2", "user-2", 20),
                        new RedemptionRef("r3", "user-1", 30),
                    ],
                    null
                ),
            OnCancel = (_, ids) => ids.Select(id => new CanceledRedemption(id, 10)).ToList(),
        };

        var result = await CreateRefunder(api).RefundAsync("user-1", Token);

        Assert.True(result.Success);
        Assert.Equal(2, result.RefundedCount);
        Assert.Equal(20L, result.RefundedPoints);
        Assert.Equal(["r1", "r3"], api.CancelCalls.Single().Ids);
    }

    [Fact]
    public async Task RefundPaginatesUntilCursorIsEmpty()
    {
        var pages = new Queue<RedemptionPage>([
            new RedemptionPage([new RedemptionRef("r1", "user-1", 5)], "cursor-1"),
            new RedemptionPage([new RedemptionRef("r2", "user-1", 7)], null),
        ]);
        var requestedCursors = new List<string?>();
        var api = new FakeRedemptionApi
        {
            Rewards = [new RewardRef("reward-1")],
            OnGetRedemptions = (_, after) =>
            {
                requestedCursors.Add(after);
                return pages.Dequeue();
            },
            OnCancel = (_, ids) =>
                ids.Select(id => new CanceledRedemption(id, id == "r1" ? 5 : 7)).ToList(),
        };

        var result = await CreateRefunder(api).RefundAsync("user-1", Token);

        Assert.Equal([null, "cursor-1"], requestedCursors);
        Assert.True(result.Success);
        Assert.Equal(2, result.RefundedCount);
        Assert.Equal(12L, result.RefundedPoints);
    }

    [Fact]
    public async Task RefundCancelsInChunksOfFifty()
    {
        var api = new FakeRedemptionApi
        {
            Rewards = [new RewardRef("reward-1")],
            OnGetRedemptions = (_, _) =>
                new RedemptionPage(
                    Enumerable
                        .Range(1, 120)
                        .Select(index => new RedemptionRef($"r{index}", "user-1", 1))
                        .ToList(),
                    null
                ),
            OnCancel = (_, ids) => ids.Select(id => new CanceledRedemption(id, 1)).ToList(),
        };

        var result = await CreateRefunder(api).RefundAsync("user-1", Token);

        Assert.Equal([50, 50, 20], api.CancelCalls.Select(call => call.Ids.Count));
        Assert.Equal(120, result.RefundedCount);
        Assert.Equal(120L, result.RefundedPoints);
    }

    [Fact]
    public async Task RefundSumsOnlyActuallyCanceledRedemptions()
    {
        var api = new FakeRedemptionApi
        {
            Rewards = [new RewardRef("reward-1")],
            OnGetRedemptions = (_, _) =>
                new RedemptionPage(
                    [
                        new RedemptionRef("r1", "user-1", 100),
                        new RedemptionRef("r2", "user-1", 200),
                        new RedemptionRef("r3", "user-1", 300),
                    ],
                    null
                ),
            OnCancel = (_, _) =>
                [new CanceledRedemption("r1", 100), new CanceledRedemption("r3", 300)],
        };

        var result = await CreateRefunder(api).RefundAsync("user-1", Token);

        Assert.True(result.Success);
        Assert.Equal(2, result.RefundedCount);
        Assert.Equal(400L, result.RefundedPoints);
    }

    [Fact]
    public async Task FailingRewardDoesNotStopOthersAndMarksResultUnsuccessful()
    {
        var api = new FakeRedemptionApi
        {
            Rewards = [new RewardRef("reward-1"), new RewardRef("reward-2")],
            FailingRewards = { "reward-1" },
            OnGetRedemptions = (rewardId, _) =>
                rewardId == "reward-2"
                    ? new RedemptionPage([new RedemptionRef("r1", "user-1", 50)], null)
                    : new RedemptionPage([], null),
            OnCancel = (_, ids) => ids.Select(id => new CanceledRedemption(id, 50)).ToList(),
        };

        var result = await CreateRefunder(api).RefundAsync("user-1", Token);

        Assert.False(result.Success);
        Assert.Equal(1, result.RefundedCount);
        Assert.Equal(50L, result.RefundedPoints);
        Assert.Equal("reward-2", api.CancelCalls.Single().RewardId);
    }

    [Fact]
    public async Task EmptyMatchReturnsSuccessfulEmptyResult()
    {
        var api = new FakeRedemptionApi
        {
            Rewards = [new RewardRef("reward-1")],
            OnGetRedemptions = (_, _) =>
                new RedemptionPage([new RedemptionRef("r1", "other-user", 10)], null),
        };

        var result = await CreateRefunder(api).RefundAsync("user-1", Token);

        Assert.True(result.Success);
        Assert.Equal(0, result.RefundedCount);
        Assert.Equal(0L, result.RefundedPoints);
        Assert.Empty(api.CancelCalls);
    }

    [Fact]
    public async Task UnavailableRewardsListReturnsUnsuccessfulEmptyResult()
    {
        var api = new FakeRedemptionApi
        {
            RewardsFailure = new InvalidOperationException("Twitch access token is not available"),
        };

        var result = await CreateRefunder(api).RefundAsync("user-1", Token);

        Assert.False(result.Success);
        Assert.Equal(0, result.RefundedCount);
        Assert.Equal(0L, result.RefundedPoints);
    }

    private static PendingRedemptionRefunder CreateRefunder(FakeRedemptionApi api) =>
        new(api, NullLogger<PendingRedemptionRefunder>.Instance);

    private sealed class FakeRedemptionApi : ITwitchRedemptionApi
    {
        public IReadOnlyList<RewardRef> Rewards { get; set; } = [];

        public Exception? RewardsFailure { get; set; }

        public Func<string, string?, RedemptionPage> OnGetRedemptions { get; set; } =
            (_, _) => new RedemptionPage([], null);

        public Func<
            string,
            IReadOnlyList<string>,
            IReadOnlyList<CanceledRedemption>
        > OnCancel { get; set; } =
            (_, ids) => ids.Select(id => new CanceledRedemption(id, 0)).ToList();

        public HashSet<string> FailingRewards { get; } = [];

        public List<(string RewardId, IReadOnlyList<string> Ids)> CancelCalls { get; } = [];

        public Task<IReadOnlyList<RewardRef>> GetManageableRewardsAsync(CancellationToken ct) =>
            RewardsFailure is null
                ? Task.FromResult(Rewards)
                : Task.FromException<IReadOnlyList<RewardRef>>(RewardsFailure);

        public Task<RedemptionPage> GetUnfulfilledRedemptionsAsync(
            string rewardId,
            string? after,
            CancellationToken ct
        )
        {
            if (FailingRewards.Contains(rewardId))
            {
                throw new HttpRequestException("Helix failed");
            }

            return Task.FromResult(OnGetRedemptions(rewardId, after));
        }

        public Task<IReadOnlyList<CanceledRedemption>> CancelRedemptionsAsync(
            string rewardId,
            IReadOnlyList<string> redemptionIds,
            CancellationToken ct
        )
        {
            CancelCalls.Add((rewardId, redemptionIds));
            return Task.FromResult(OnCancel(rewardId, redemptionIds));
        }
    }
}
