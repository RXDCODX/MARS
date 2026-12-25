using MARS.Shared.Kernel.Observability;
using MARS.Tekken.Application.Models;
using MARS.Tekken.Application.Ports;
using MARS.Tekken.Application.Services;
using MARS.Tekken.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Tekken.Tests;

public sealed class TekkenServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Preview_FormatsPlayerAndLoadsSteamProfile()
    {
        var fixture = new Fixture();
        fixture.Api.Profile = Profile("Kazuya Mishima", 25, 200_000);

        var result = await fixture.Service.PreviewAsync(
            "2MB5-qq2Y-Q7N8",
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Success);
        Assert.Equal("2MB5qq2YQ7N8", result.Result!.TekkenId);
        Assert.Equal("2MB5-qq2Y-Q7N8", result.Result.DisplayTekkenId);
        Assert.Equal("SteamNick", result.Result.SteamNickname);
        Assert.Equal("https://avatars.example/a.jpg", result.Result.AvatarUrl);
        Assert.Equal("Kazuya Mishima", result.Result.MainCharaName);
        Assert.Equal("Tekken King", result.Result.MainCharaRankName);
        Assert.Equal(1, fixture.Api.ResolveCalls);
    }

    [Fact]
    public async Task Preview_RejectsInvalidTekkenIdWithoutApiCall()
    {
        var fixture = new Fixture();

        var result = await fixture.Service.PreviewAsync(
            "bad",
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Equal(0, fixture.Api.ProfileCalls);
        Assert.Equal(0, fixture.Api.ResolveCalls);
    }

    [Fact]
    public async Task Confirm_ImportsLast24HoursAndSetsBaseline()
    {
        var fixture = new Fixture();
        fixture.Api.History =
        [
            Battle("old", Start.AddHours(-25), true),
            Battle("win", Start.AddHours(-2), true),
            Battle("loss", Start.AddHours(-1), false),
        ];

        var result = await fixture.Service.ConfirmAsync(
            "2MB5qq2YQ7N8",
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Success);
        Assert.Equal(1, result.Result!.Stats!.Wins);
        Assert.Equal(1, result.Result.Stats.Losses);
        Assert.Equal(0, result.Result.Stats.PointsGained);
        Assert.Equal(0, result.Result.Stats.PointsLost);
        Assert.Equal(2, fixture.Repository.Battles.Count);
        Assert.Empty(fixture.Repository.PointChanges);
        Assert.Equal(200_000, fixture.Repository.Target!.BaselineRankPoint);
        Assert.Equal(0, fixture.Api.OwnSummaryCalls);
    }

    [Fact]
    public async Task Poll_UsesLatestBattleCharacterFromOwnSummary()
    {
        var fixture = new Fixture();
        fixture.Api.Profile = Profile("RXDCODX", 34, 356_305, "chr_0029");
        fixture.Api.OwnSummary = new TekkenOwnSummary(
            "2MB5qq2YQ7N8",
            [
                new TekkenCharacterRank("chr_0029", 34, 356_305),
                new TekkenCharacterRank("chr_0046", 30, 288_690),
            ]
        );
        await fixture.Service.ConfirmAsync("2MB5qq2YQ7N8", TestContext.Current.CancellationToken);
        fixture.Clock.Advance(TimeSpan.FromSeconds(45));
        fixture.Api.History =
        [
            Battle("older", Start.AddHours(-2), true, "chr_0000"),
            Battle("latest", Start.AddHours(-1), false, "chr_0046"),
        ];

        await fixture.Service.PollAsync(TestContext.Current.CancellationToken);

        var target = fixture.Repository.Target!;
        Assert.Equal("chr_0046", target.MainCharaId);
        Assert.Equal("Kunimitsu", target.MainCharaName);
        Assert.Equal(30, target.MainCharaRank);
        Assert.Equal("God of Destruction I", target.MainCharaRankName);
        Assert.Equal(288_690, target.MainCharaRankPoint);
        Assert.Equal("chr_0046", target.BaselineCharaId);
        Assert.Equal(288_690, target.BaselineRankPoint);
        Assert.Empty(fixture.Repository.PointChanges);
        Assert.Equal(1, fixture.Api.OwnSummaryCalls);
        Assert.Equal("76561198000000000", fixture.Api.LastSummaryPUserId);
        Assert.Contains(
            fixture.Activity.Entries,
            entry => entry.Action == "character-changed" && entry.Metadata?["current"] == "chr_0046"
        );

        var overlay = await fixture.Service.GetOverlayAsync(TestContext.Current.CancellationToken);

        Assert.Equal("chr_0046", overlay.Target!.MainCharaId);
        Assert.Equal("Kunimitsu", overlay.Target.MainCharaName);
        Assert.Equal(30, overlay.Stats!.CurrentRank);
        Assert.Equal("God of Destruction I", overlay.Stats.CurrentRankName);
        Assert.Equal(288_690, overlay.Stats.CurrentRankPoint);
    }

    [Fact]
    public async Task Poll_RecordsDeltaUsingSelectedCharacterPoints()
    {
        var fixture = new Fixture();
        fixture.Api.Profile = Profile("RXDCODX", 34, 356_305, "chr_0029");
        fixture.Api.OwnSummary = new TekkenOwnSummary(
            "2MB5qq2YQ7N8",
            [new TekkenCharacterRank("chr_0046", 30, 288_690)]
        );
        fixture.Api.History = [Battle("b0", Start.AddHours(-1), true, "chr_0046")];
        await fixture.Service.ConfirmAsync("2MB5qq2YQ7N8", TestContext.Current.CancellationToken);

        Assert.Equal("chr_0046", fixture.Repository.Target!.MainCharaId);
        Assert.Equal("chr_0046", fixture.Repository.Target.BaselineCharaId);
        Assert.Equal(288_690, fixture.Repository.Target.BaselineRankPoint);

        fixture.Clock.Advance(TimeSpan.FromSeconds(45));
        fixture.Api.History =
        [
            Battle("b0", Start.AddHours(-1), true, "chr_0046"),
            Battle("b1", Start.AddMinutes(-1), true, "chr_0046"),
        ];
        fixture.Api.OwnSummary = new TekkenOwnSummary(
            "2MB5qq2YQ7N8",
            [new TekkenCharacterRank("chr_0046", 30, 288_700)]
        );

        await fixture.Service.PollAsync(TestContext.Current.CancellationToken);

        var change = Assert.Single(fixture.Repository.PointChanges);
        Assert.Equal(10, change.Delta);
        Assert.Equal("chr_0046", change.CharaId);
        Assert.Equal("b1", change.BattleId);
        Assert.Equal(288_700, fixture.Repository.Target!.MainCharaRankPoint);
        Assert.DoesNotContain(
            fixture.Activity.Entries,
            entry => entry.Action == "character-changed"
        );
    }

    [Fact]
    public async Task Poll_FallsBackToProfileWhenOwnSummaryUnavailable()
    {
        var fixture = new Fixture();
        fixture.Api.Profile = Profile("RXDCODX", 34, 356_305, "chr_0029");
        fixture.Api.History = [Battle("b1", Start.AddHours(-1), true, "chr_0046")];
        fixture.Api.OwnSummaryThrow = new TekkenApiException("Нет связи с Tekken API.");

        await fixture.Service.ConfirmAsync("2MB5qq2YQ7N8", TestContext.Current.CancellationToken);

        var target = fixture.Repository.Target!;
        Assert.Equal("chr_0029", target.MainCharaId);
        Assert.Equal("Leroy Smith", target.MainCharaName);
        Assert.Equal(34, target.MainCharaRank);
        Assert.Equal(356_305, target.MainCharaRankPoint);
        Assert.Equal(1, fixture.Api.OwnSummaryCalls);
    }

    [Fact]
    public async Task Poll_FallsBackToProfileWhenOwnSummaryBelongsToAnotherPolaris()
    {
        var fixture = new Fixture();
        fixture.Api.Profile = Profile("RXDCODX", 34, 356_305, "chr_0029");
        fixture.Api.History = [Battle("b1", Start.AddHours(-1), true, "chr_0046")];
        fixture.Api.OwnSummary = new TekkenOwnSummary(
            "OTHERPLAYER01",
            [new TekkenCharacterRank("chr_0046", 30, 288_690)]
        );

        await fixture.Service.ConfirmAsync("2MB5qq2YQ7N8", TestContext.Current.CancellationToken);

        Assert.Equal("chr_0029", fixture.Repository.Target!.MainCharaId);
        Assert.Equal(356_305, fixture.Repository.Target.MainCharaRankPoint);
    }

    [Fact]
    public async Task Poll_FallsBackToProfileWhenOwnSummaryHasNoLastCharacter()
    {
        var fixture = new Fixture();
        fixture.Api.Profile = Profile("RXDCODX", 34, 356_305, "chr_0029");
        fixture.Api.History = [Battle("b1", Start.AddHours(-1), true, "chr_0046")];
        fixture.Api.OwnSummary = new TekkenOwnSummary(
            "2MB5qq2YQ7N8",
            [new TekkenCharacterRank("chr_0029", 34, 356_305)]
        );

        await fixture.Service.ConfirmAsync("2MB5qq2YQ7N8", TestContext.Current.CancellationToken);

        Assert.Equal("chr_0029", fixture.Repository.Target!.MainCharaId);
        Assert.Equal(356_305, fixture.Repository.Target.MainCharaRankPoint);
    }

    [Fact]
    public async Task Poll_IgnoresBattlesOlderThan24HoursForCharacterSelection()
    {
        var fixture = new Fixture();
        fixture.Api.Profile = Profile("RXDCODX", 34, 356_305, "chr_0029");
        fixture.Api.History = [Battle("old", Start.AddHours(-25), true, "chr_0046")];
        fixture.Api.OwnSummary = new TekkenOwnSummary(
            "2MB5qq2YQ7N8",
            [new TekkenCharacterRank("chr_0046", 30, 288_690)]
        );

        await fixture.Service.ConfirmAsync("2MB5qq2YQ7N8", TestContext.Current.CancellationToken);

        Assert.Equal("chr_0029", fixture.Repository.Target!.MainCharaId);
        Assert.Equal(34, fixture.Repository.Target.MainCharaRank);
        Assert.Equal(0, fixture.Api.OwnSummaryCalls);
    }

    [Fact]
    public async Task Poll_RecordsSingleBattlePointDeltaAndClearsError()
    {
        var fixture = new Fixture();
        await fixture.Service.ConfirmAsync("2MB5qq2YQ7N8", TestContext.Current.CancellationToken);
        fixture.Clock.Advance(TimeSpan.FromSeconds(45));
        fixture.Repository.Target!.LastError = "старая ошибка";
        fixture.Api.Profile = Profile("Kazuya Mishima", 25, 200_400);
        fixture.Api.History = [Battle("win1", Start.AddHours(1), true)];

        await fixture.Service.PollAsync(TestContext.Current.CancellationToken);

        Assert.Single(fixture.Repository.Battles);
        var change = Assert.Single(fixture.Repository.PointChanges);
        Assert.Equal(400, change.Delta);
        Assert.Equal("win1", change.BattleId);
        Assert.Equal("single", change.Kind);
        Assert.Null(fixture.Repository.Target.LastError);
        Assert.Contains(
            fixture.Activity.Entries,
            entry =>
                entry.Action == "poll-recovered"
                && entry.Outcome == BusinessActivityOutcome.Succeeded
        );
        Assert.Contains(
            fixture.Activity.Entries,
            entry =>
                entry.Action == "battles-recorded"
                && entry.Outcome == BusinessActivityOutcome.Succeeded
        );
        Assert.Contains(
            fixture.Activity.Entries,
            entry =>
                entry.Action == "rank-points-changed"
                && entry.Outcome == BusinessActivityOutcome.Succeeded
        );
    }

    [Fact]
    public async Task Poll_WhenSeveralBattlesArrive_WritesGeneralDelta()
    {
        var fixture = new Fixture();
        await fixture.Service.ConfirmAsync("2MB5qq2YQ7N8", TestContext.Current.CancellationToken);
        fixture.Clock.Advance(TimeSpan.FromSeconds(45));
        fixture.Api.Profile = Profile("Kazuya Mishima", 25, 199_500);
        fixture.Api.History =
        [
            Battle("b1", Start.AddHours(1), true),
            Battle("b2", Start.AddMinutes(62), false),
        ];

        await fixture.Service.PollAsync(TestContext.Current.CancellationToken);

        var change = Assert.Single(fixture.Repository.PointChanges);
        Assert.Equal(-500, change.Delta);
        Assert.Null(change.BattleId);
        Assert.Equal("batch", change.Kind);
    }

    [Fact]
    public async Task Poll_WhenMainCharacterChanges_ResetsBaselineWithoutDelta()
    {
        var fixture = new Fixture();
        await fixture.Service.ConfirmAsync("2MB5qq2YQ7N8", TestContext.Current.CancellationToken);
        fixture.Clock.Advance(TimeSpan.FromSeconds(45));
        fixture.Api.Profile = new TekkenProfile(
            "76561198000000000",
            "RXDCODX",
            "2MB5qq2YQ7N8",
            "76561198000000000",
            3,
            "chr_0014",
            30,
            309_000,
            350_000
        );

        await fixture.Service.PollAsync(TestContext.Current.CancellationToken);

        Assert.Empty(fixture.Repository.PointChanges);
        Assert.Equal("chr_0014", fixture.Repository.Target!.BaselineCharaId);
        Assert.Equal(309_000, fixture.Repository.Target.BaselineRankPoint);
        Assert.Contains(
            fixture.Activity.Entries,
            entry =>
                entry.Action == "character-changed"
                && entry.Outcome == BusinessActivityOutcome.Succeeded
        );
    }

    [Fact]
    public async Task Status_ComputesGainedLostBalanceAndWindow()
    {
        var fixture = new Fixture();
        fixture.Repository.Target = new TrackedTarget
        {
            PolarisId = "2MB5qq2YQ7N8",
            DisplayTekkenId = "2MB5-qq2Y-Q7N8",
            PlayerName = "RXDCODX",
            Platform = 3,
            PlatformLabel = "Steam",
            MainCharaRank = 25,
            MainCharaRankName = "Tekken King",
            MainCharaRankPoint = 200_400,
            TrackingStartedAtUtc = Start,
        };
        fixture.Repository.Battles.AddRange([
            new RankedBattle
            {
                BattleId = "a",
                PolarisId = "2MB5qq2YQ7N8",
                BattleAtUtc = Start.AddHours(-1),
                IsWin = true,
            },
            new RankedBattle
            {
                BattleId = "b",
                PolarisId = "2MB5qq2YQ7N8",
                BattleAtUtc = Start.AddHours(-2),
                IsWin = false,
            },
            new RankedBattle
            {
                BattleId = "c",
                PolarisId = "2MB5qq2YQ7N8",
                BattleAtUtc = Start.AddHours(-25),
                IsWin = true,
            },
        ]);
        fixture.Repository.PointChanges.AddRange([
            new RankPointChange
            {
                PolarisId = "2MB5qq2YQ7N8",
                Delta = 400,
                ObservedAtUtc = Start.AddHours(-1),
            },
            new RankPointChange
            {
                PolarisId = "2MB5qq2YQ7N8",
                Delta = -150,
                ObservedAtUtc = Start.AddHours(-2),
            },
            new RankPointChange
            {
                PolarisId = "2MB5qq2YQ7N8",
                Delta = 999,
                ObservedAtUtc = Start.AddHours(-26),
            },
        ]);

        var status = await fixture.Service.GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, status.Stats!.Wins);
        Assert.Equal(1, status.Stats.Losses);
        Assert.Equal(400, status.Stats.PointsGained);
        Assert.Equal(150, status.Stats.PointsLost);
        Assert.Equal(250, status.Stats.PointsBalance);
        Assert.Equal(25, status.Stats.CurrentRank);
    }

    [Fact]
    public async Task Poll_WhenApiUnavailable_SetsErrorAndKeepsTarget()
    {
        var fixture = new Fixture();
        await fixture.Service.ConfirmAsync("2MB5qq2YQ7N8", TestContext.Current.CancellationToken);
        fixture.Api.Throw = new TekkenApiException("Нет связи с Tekken API.");

        await fixture.Service.PollAsync(TestContext.Current.CancellationToken);
        await fixture.Service.PollAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Нет связи с Tekken API.", fixture.Repository.Target!.LastError);
        Assert.Single(
            fixture.Activity.Entries,
            entry =>
                entry.Action == "poll-failed" && entry.Outcome == BusinessActivityOutcome.Failed
        );
    }

    [Fact]
    public async Task SetPollInterval_ValidatesBoundsAndNotifies()
    {
        var fixture = new Fixture();

        var rejected = await fixture.Service.SetPollIntervalAsync(
            5,
            TestContext.Current.CancellationToken
        );
        var accepted = await fixture.Service.SetPollIntervalAsync(
            90,
            TestContext.Current.CancellationToken
        );

        Assert.False(rejected.Success);
        Assert.True(accepted.Success);
        Assert.Equal(90, accepted.Result!.PollIntervalSeconds);
        Assert.Contains(
            fixture.Activity.Entries,
            entry =>
                entry.Action == "poll-interval-changed"
                && entry.ActorType == "admin"
                && entry.Metadata?["new"] == "90"
        );
    }

    [Fact]
    public async Task Overlay_ReturnsTrackingSnapshotAndIdleState()
    {
        var fixture = new Fixture();
        var idle = await fixture.Service.GetOverlayAsync(TestContext.Current.CancellationToken);
        Assert.False(idle.IsTracking);

        await fixture.Service.ConfirmAsync("2MB5qq2YQ7N8", TestContext.Current.CancellationToken);

        var overlay = await fixture.Service.GetOverlayAsync(TestContext.Current.CancellationToken);

        Assert.True(overlay.IsTracking);
        Assert.NotNull(overlay.Target);
        Assert.NotNull(overlay.Stats);
    }

    [Fact]
    public async Task Refresh_PollsImmediatelyAndRejectsMissingTarget()
    {
        var fixture = new Fixture();
        var missing = await fixture.Service.RefreshAsync(TestContext.Current.CancellationToken);
        Assert.False(missing.Success);

        await fixture.Service.ConfirmAsync("2MB5qq2YQ7N8", TestContext.Current.CancellationToken);
        fixture.Clock.Advance(TimeSpan.FromSeconds(45));
        fixture.Api.History = [Battle("fresh", Start.AddHours(1), true)];

        var refreshed = await fixture.Service.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.True(refreshed.Success);
        Assert.Equal(1, refreshed.Result!.Stats!.Wins);
        Assert.Contains(fixture.Activity.Entries, entry => entry.Action == "refresh-requested");
    }

    [Fact]
    public async Task PollSignal_WaitCompletesAfterNotify()
    {
        var signal = new TekkenPollSignal();
        signal.Notify();

        await signal.WaitAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task DeleteTarget_ClearsStoredData()
    {
        var fixture = new Fixture();
        await fixture.Service.ConfirmAsync("2MB5qq2YQ7N8", TestContext.Current.CancellationToken);
        fixture.Repository.Battles.Add(
            new RankedBattle
            {
                BattleId = "x",
                PolarisId = "2MB5qq2YQ7N8",
                BattleAtUtc = Start,
            }
        );

        var result = await fixture.Service.DeleteTargetAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Null(fixture.Repository.Target);
        Assert.Empty(fixture.Repository.Battles);
        Assert.Empty(fixture.Repository.PointChanges);
    }

    private static TekkenProfile Profile(
        string playerName,
        int rank,
        int rankPoint,
        string charaId = "chr_0008"
    ) =>
        new(
            "76561198000000000",
            playerName,
            "2MB5qq2YQ7N8",
            "76561198000000000",
            3,
            charaId,
            rank,
            rankPoint,
            400_000
        );

    private static TekkenBattleRecord Battle(
        string id,
        DateTimeOffset at,
        bool win,
        string charaId = "chr_0008"
    ) => new(id, at, win, charaId, "opp", "Opponent");

    private sealed class Fixture
    {
        public FakeTimeProvider Clock { get; } = new(Start);
        public FakeRepository Repository { get; } = new();
        public FakeApi Api { get; } = new();
        public FakeSteamProfiles SteamProfiles { get; } = new();
        public TekkenPollSignal Signal { get; } = new();
        public RecordingActivityLogger Activity { get; } = new();
        public TekkenService Service { get; }

        public Fixture()
        {
            Service = new TekkenService(
                Repository,
                Api,
                SteamProfiles,
                Signal,
                Activity,
                Clock,
                NullLogger<TekkenService>.Instance
            );
        }
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }

    private sealed class RecordingActivityLogger : IBusinessActivityLogger
    {
        public List<BusinessActivity> Entries { get; } = [];

        public void Log(BusinessActivity activity) => Entries.Add(activity);

        public void Log(BusinessActivity activity, Exception exception) => Entries.Add(activity);
    }

    private sealed class FakeSteamProfiles : ISteamProfileClient
    {
        public Task<SteamPublicProfile?> GetPublicProfileAsync(
            string steamId64,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<SteamPublicProfile?>(
                new SteamPublicProfile("SteamNick", "https://avatars.example/a.jpg")
            );
    }

    private sealed class FakeApi : ITekkenApiClient
    {
        public int ProfileCalls { get; private set; }

        public int ResolveCalls { get; private set; }

        public int OwnSummaryCalls { get; private set; }

        public string? LastSummaryPUserId { get; private set; }

        public TekkenOwnSummary OwnSummary { get; set; } = new("2MB5qq2YQ7N8", []);

        public Exception? OwnSummaryThrow { get; set; }

        public string UserId { get; set; } = "017104210405202738";

        public Exception? Throw { get; set; }

        public TekkenProfile Profile { get; set; } = Profile("RXDCODX", 25, 200_000);

        public IReadOnlyList<TekkenBattleRecord> History { get; set; } = [];

        public Task<string> ResolveUserIdAsync(
            string polarisId,
            CancellationToken cancellationToken = default
        )
        {
            ResolveCalls++;

            if (Throw is not null)
            {
                throw Throw;
            }

            return Task.FromResult(UserId);
        }

        public Task<TekkenProfile> GetProfileAsync(
            string userId,
            CancellationToken cancellationToken = default
        )
        {
            ProfileCalls++;

            if (Throw is not null)
            {
                throw Throw;
            }

            return Task.FromResult(Profile);
        }

        public Task<IReadOnlyList<TekkenBattleRecord>> GetRankedHistoryAsync(
            string polarisId,
            CancellationToken cancellationToken = default
        )
        {
            if (Throw is not null)
            {
                throw Throw;
            }

            return Task.FromResult(History);
        }

        public Task<TekkenOwnSummary> GetOwnSummaryAsync(
            string pUserId,
            CancellationToken cancellationToken = default
        )
        {
            OwnSummaryCalls++;
            LastSummaryPUserId = pUserId;

            if (OwnSummaryThrow is not null)
            {
                throw OwnSummaryThrow;
            }

            return Task.FromResult(OwnSummary);
        }
    }

    private sealed class FakeRepository : ITekkenRepository
    {
        public TrackerSettings Settings { get; set; } = new();
        public TrackedTarget? Target { get; set; }
        public List<RankedBattle> Battles { get; } = [];
        public List<RankPointChange> PointChanges { get; } = [];
        public TekkenConnectionState? Connection { get; set; }

        public Task<TrackerSettings> GetSettingsAsync(
            CancellationToken cancellationToken = default
        ) => Task.FromResult(Settings);

        public Task SaveSettingsAsync(
            TrackerSettings settings,
            CancellationToken cancellationToken = default
        )
        {
            Settings = settings;
            return Task.CompletedTask;
        }

        public Task<TrackedTarget?> GetTargetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Target);

        public Task SaveTargetAsync(
            TrackedTarget target,
            CancellationToken cancellationToken = default
        )
        {
            Target = target;
            return Task.CompletedTask;
        }

        public Task<TekkenConnectionState?> GetConnectionAsync(
            CancellationToken cancellationToken = default
        ) => Task.FromResult(Connection);

        public Task SaveConnectionAsync(
            TekkenConnectionState connection,
            CancellationToken cancellationToken = default
        )
        {
            Connection = connection;
            return Task.CompletedTask;
        }

        public Task<IReadOnlySet<string>> GetKnownBattleIdsAsync(
            string polarisId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlySet<string>>(
                Battles.Select(battle => battle.BattleId).ToHashSet(StringComparer.Ordinal)
            );

        public Task SavePollResultAsync(
            TrackedTarget target,
            IReadOnlyCollection<RankedBattle> newBattles,
            RankPointChange? pointChange,
            CancellationToken cancellationToken = default
        )
        {
            Target = target;
            Battles.AddRange(newBattles);

            if (pointChange is not null)
            {
                PointChanges.Add(pointChange);
            }

            return Task.CompletedTask;
        }

        public Task ClearTargetAndDataAsync(CancellationToken cancellationToken = default)
        {
            Target = null;
            Battles.Clear();
            PointChanges.Clear();
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<RankedBattle>> GetBattlesSinceAsync(
            string polarisId,
            DateTimeOffset sinceUtc,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyList<RankedBattle>>(
                Battles
                    .Where(battle =>
                        battle.PolarisId == polarisId && battle.BattleAtUtc >= sinceUtc
                    )
                    .ToList()
            );

        public Task<IReadOnlyList<RankPointChange>> GetPointChangesSinceAsync(
            string polarisId,
            DateTimeOffset sinceUtc,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyList<RankPointChange>>(
                PointChanges
                    .Where(change =>
                        change.PolarisId == polarisId && change.ObservedAtUtc >= sinceUtc
                    )
                    .ToList()
            );
    }
}
