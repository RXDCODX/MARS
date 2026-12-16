using MARS.Tekken.Domain.Entities;
using MARS.Tekken.Infrastructure.Postgres.Data;
using MARS.Tekken.Infrastructure.Postgres.Repositories;
using MARS.TestKit.Postgres;

namespace MARS.Tekken.Tests;

public sealed class TekkenRepositoryTests : IDisposable
{
    private readonly TekkenTestDbContextFactory _factory = new();

    [Fact]
    public async Task SavePollResult_DeduplicatesAndClearRemovesTargetData()
    {
        var ct = TestContext.Current.CancellationToken;
        var repository = new TekkenRepository(_factory);
        var target = new TrackedTarget
        {
            PolarisId = "2MB5qq2YQ7N8",
            DisplayTekkenId = "2MB5-qq2Y-Q7N8",
            PlayerName = "RXDCODX",
            Platform = 3,
            PlatformLabel = "Steam",
            TrackingStartedAtUtc = DateTimeOffset.UtcNow,
        };
        var battle = new RankedBattle
        {
            BattleId = "battle-1",
            PolarisId = target.PolarisId,
            BattleAtUtc = DateTimeOffset.UtcNow,
            IsWin = true,
        };

        await repository.SavePollResultAsync(
            target,
            [battle],
            new RankPointChange
            {
                PolarisId = target.PolarisId,
                Delta = 100,
                ObservedAtUtc = DateTimeOffset.UtcNow,
                BattleId = battle.BattleId,
                Kind = "single",
            },
            ct
        );

        Assert.Contains("battle-1", await repository.GetKnownBattleIdsAsync(target.PolarisId, ct));
        Assert.Single(
            await repository.GetBattlesSinceAsync(
                target.PolarisId,
                DateTimeOffset.UtcNow.AddHours(-1),
                ct
            )
        );
        Assert.Single(
            await repository.GetPointChangesSinceAsync(
                target.PolarisId,
                DateTimeOffset.UtcNow.AddHours(-1),
                ct
            )
        );

        await repository.ClearTargetAndDataAsync(ct);

        Assert.Null(await repository.GetTargetAsync(ct));
        Assert.Empty(await repository.GetKnownBattleIdsAsync(target.PolarisId, ct));
        Assert.Empty(
            await repository.GetPointChangesSinceAsync(
                target.PolarisId,
                DateTimeOffset.UtcNow.AddHours(-1),
                ct
            )
        );
    }

    public void Dispose() => _factory.Dispose();
}
