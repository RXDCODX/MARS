using MARS.Shared.Constants.Tekken;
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

    [Fact]
    public async Task SettingsTargetAndConnectionAreUpserted()
    {
        var ct = TestContext.Current.CancellationToken;
        var repository = new TekkenRepository(_factory);

        var settings = await repository.GetSettingsAsync(ct);
        Assert.Equal(
            TrackerSettingsConstants.DefaultPollIntervalSeconds,
            settings.PollIntervalSeconds
        );
        settings.PollIntervalSeconds = 90;
        await repository.SaveSettingsAsync(settings, ct);
        Assert.Equal(90, (await repository.GetSettingsAsync(ct)).PollIntervalSeconds);

        var target = new TrackedTarget
        {
            PolarisId = "2MB5qq2YQ7N8",
            DisplayTekkenId = "2MB5-qq2Y-Q7N8",
            PlayerName = "First",
            Platform = 3,
            PlatformLabel = "Steam",
            TrackingStartedAtUtc = DateTimeOffset.UtcNow,
        };
        await repository.SaveTargetAsync(target, ct);
        target.PlayerName = "Updated";
        await repository.SavePollResultAsync(target, [], null, ct);
        var storedTarget = await repository.GetTargetAsync(ct);
        Assert.NotNull(storedTarget);
        Assert.Equal("Updated", storedTarget!.PlayerName);

        var connection = new TekkenConnectionState
        {
            BackendUserId = "backend",
            ProtectedSession = "protected-1",
        };
        await repository.SaveConnectionAsync(connection, ct);
        connection.ProtectedSession = "protected-2";
        await repository.SaveConnectionAsync(connection, ct);
        var storedConnection = await repository.GetConnectionAsync(ct);
        Assert.NotNull(storedConnection);
        Assert.Equal("protected-2", storedConnection!.ProtectedSession);
    }

    public void Dispose() => _factory.Dispose();
}
