using MARS.Shared.Kernel.Observability;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Services;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Tests.Fakes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Steam.Tests;

/// <summary>
/// Настройка сервиса из UI: аккаунт, стримеры, цели и разрешение ссылок.
/// </summary>
public sealed class SteamSettingsServiceTests
{
    private readonly InMemoryAccountRepository _accounts = new();
    private readonly InMemoryStreamerRepository _streamers = new();
    private readonly InMemoryTargetRepository _targets = new();
    private readonly StubProfileResolver _profiles = new();
    private readonly FakeSteamSession _session = new();
    private readonly InMemoryServiceSettingsRepository _serviceSettings = new();
    private readonly RecordingActivityLogger _activity = new();

    [Fact]
    public async Task SettingsDefaultToForwardInvitesEnabled()
    {
        var settings = await Service().GetSettingsAsync(TestContext.Current.CancellationToken);

        Assert.True(settings.ForwardLobbyInvites);
    }

    [Fact]
    public async Task UpdateSettingsPersistsValueAndLogsActivity()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var service = Service();

        var updated = await service.UpdateSettingsAsync(
            new SteamSettingsRequest(false),
            cancellationToken
        );

        Assert.False(updated.ForwardLobbyInvites);
        Assert.False(_serviceSettings.Settings.ForwardLobbyInvites);

        var loaded = await service.GetSettingsAsync(cancellationToken);

        Assert.False(loaded.ForwardLobbyInvites);
        Assert.Contains(
            _activity.Entries,
            entry =>
                entry.Category == "steam-settings"
                && entry.Action == "settings-updated"
                && entry.Outcome == BusinessActivityOutcome.Succeeded
        );
    }

    [Fact]
    public async Task AccountIsReturnedOrNull()
    {
        Assert.Null(await Service().GetAccountAsync(TestContext.Current.CancellationToken));

        _accounts.Account = new SteamAccount
        {
            Id = 1,
            SteamId64 = "76561197960287930",
            AccountName = "mars",
            RefreshToken = "token",
        };

        var account = await Service().GetAccountAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(account);
        Assert.Equal("mars", account.AccountName);
        Assert.True(account.HasRefreshToken);
    }

    [Fact]
    public async Task DeleteAccountRemovesSingleRow()
    {
        _accounts.Account = new SteamAccount { Id = 1, SteamId64 = "76561197960287930" };

        var result = await Service().DeleteAccountAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal(1, _accounts.DeleteCalls);
        Assert.Single(
            _activity.Entries,
            entry =>
                entry.Category == "steam-account"
                && entry.Action == "account-unlinked"
                && entry.Outcome == BusinessActivityOutcome.Succeeded
        );
    }

    [Fact]
    public async Task ResolveReturnsResolvedIdOrFails()
    {
        _profiles.Result = "76561197960287930";

        var ok = await Service()
            .ResolveAsync(
                "https://steamcommunity.com/id/mars",
                TestContext.Current.CancellationToken
            );

        Assert.True(ok.Success);
        Assert.Equal("76561197960287930", ok.Result);

        _profiles.Result = null;

        var failed = await Service().ResolveAsync("unknown", TestContext.Current.CancellationToken);

        Assert.False(failed.Success);
        Assert.Contains("SteamID64", failed.ErrorMessage ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateStreamerRejectsEmptyLoginAndDuplicate()
    {
        var service = Service();

        var empty = await service.CreateStreamerAsync(
            new SteamStreamerRequest(" "),
            TestContext.Current.CancellationToken
        );

        Assert.False(empty.Success);

        await service.CreateStreamerAsync(
            new SteamStreamerRequest("streamer"),
            TestContext.Current.CancellationToken
        );

        var duplicate = await service.CreateStreamerAsync(
            new SteamStreamerRequest("STREAMER"),
            TestContext.Current.CancellationToken
        );

        Assert.False(duplicate.Success);
        Assert.Contains(
            "уже добавлен",
            duplicate.ErrorMessage ?? string.Empty,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task CreateAndListStreamerReturnsTargets()
    {
        var service = Service();

        var created = await service.CreateStreamerAsync(
            new SteamStreamerRequest("streamer", "twitch-id", "guild", "channel"),
            TestContext.Current.CancellationToken
        );

        Assert.True(created.Success);
        Assert.NotNull(created.Result);

        var list = await service.GetStreamersAsync(TestContext.Current.CancellationToken);

        Assert.Single(list);
        Assert.Equal("streamer", list[0].TwitchLogin);
        Assert.Equal("channel", list[0].DiscordChannelId);
        Assert.Contains(
            _activity.Entries,
            entry => entry.Category == "steam-settings" && entry.Action == "streamer-created"
        );
    }

    [Fact]
    public async Task UpdateStreamerHandlesMissingAndExisting()
    {
        var service = Service();

        var missing = await service.UpdateStreamerAsync(
            99,
            new SteamStreamerRequest("streamer"),
            TestContext.Current.CancellationToken
        );

        Assert.False(missing.Success);

        var streamer = await _streamers.AddAsync(
            new SteamStreamer { TwitchLogin = "old" },
            TestContext.Current.CancellationToken
        );

        var updated = await service.UpdateStreamerAsync(
            streamer.Id,
            new SteamStreamerRequest("new", "id", "guild", "channel", IsEnabled: false),
            TestContext.Current.CancellationToken
        );

        Assert.True(updated.Success);
        Assert.Equal("new", updated.Result?.TwitchLogin);
        Assert.False(updated.Result?.IsEnabled);

        // Строка исчезла между чтением и записью — контроллер должен получить отказ, а не 500.
        var racing = Service(new RacingStreamerRepository());
        var lost = await racing.UpdateStreamerAsync(
            streamer.Id + 10,
            new SteamStreamerRequest("new"),
            TestContext.Current.CancellationToken
        );

        Assert.False(lost.Success);
        Assert.Single(
            _activity.Entries,
            entry => entry.Category == "steam-settings" && entry.Action == "streamer-updated"
        );
    }

    [Fact]
    public async Task DeleteStreamerReportsMissing()
    {
        var service = Service();

        var missing = await service.DeleteStreamerAsync(5, TestContext.Current.CancellationToken);

        Assert.False(missing.Success);

        var streamer = await _streamers.AddAsync(
            new SteamStreamer { TwitchLogin = "streamer" },
            TestContext.Current.CancellationToken
        );

        Assert.True(
            (
                await service.DeleteStreamerAsync(
                    streamer.Id,
                    TestContext.Current.CancellationToken
                )
            ).Success
        );
        Assert.Single(
            _activity.Entries,
            entry => entry.Category == "steam-settings" && entry.Action == "streamer-deleted"
        );
    }

    [Fact]
    public async Task CreateTargetValidatesStreamerAndSteamId()
    {
        var service = Service();

        var noStreamer = await service.CreateTargetAsync(
            1,
            new SteamTargetRequest("76561197960287930"),
            TestContext.Current.CancellationToken
        );

        Assert.False(noStreamer.Success);

        var streamer = await _streamers.AddAsync(
            new SteamStreamer { TwitchLogin = "streamer" },
            TestContext.Current.CancellationToken
        );

        var badId = await service.CreateTargetAsync(
            streamer.Id,
            new SteamTargetRequest("12345"),
            TestContext.Current.CancellationToken
        );

        Assert.False(badId.Success);
        Assert.Contains("17 цифр", badId.ErrorMessage ?? string.Empty, StringComparison.Ordinal);

        var created = await service.CreateTargetAsync(
            streamer.Id,
            new SteamTargetRequest(
                "76561197960287930",
                DiscordUserId: "user",
                AppIds: [730],
                MessageTemplate: "{game}",
                SendNonJoinableLobbies: false
            ),
            TestContext.Current.CancellationToken
        );

        Assert.True(created.Success);
        Assert.Equal([730], created.Result?.AppIds);
        Assert.False(created.Result?.SendNonJoinableLobbies);
        Assert.Single(
            _activity.Entries,
            entry => entry.Category == "steam-settings" && entry.Action == "target-created"
        );
    }

    [Fact]
    public async Task UpdateTargetHandlesMissingAndInvalidId()
    {
        var service = Service();

        var missing = await service.UpdateTargetAsync(
            42,
            new SteamTargetRequest("76561197960287930"),
            TestContext.Current.CancellationToken
        );

        Assert.False(missing.Success);

        var streamer = await _streamers.AddAsync(
            new SteamStreamer { TwitchLogin = "streamer" },
            TestContext.Current.CancellationToken
        );
        var target = await _targets.AddAsync(
            new SteamTarget
            {
                StreamerId = streamer.Id,
                SteamId64 = "76561197960287930",
                AppIds = [730],
            },
            TestContext.Current.CancellationToken
        );

        var invalid = await service.UpdateTargetAsync(
            target.Id,
            new SteamTargetRequest("bad"),
            TestContext.Current.CancellationToken
        );

        Assert.False(invalid.Success);

        var updated = await service.UpdateTargetAsync(
            target.Id,
            new SteamTargetRequest(
                "76561197960287931",
                DiscordUserId: "user",
                AppIds: [570],
                MessageTemplate: "template",
                SendNonJoinableLobbies: false
            ),
            TestContext.Current.CancellationToken
        );

        Assert.True(updated.Success);
        Assert.Equal("76561197960287931", updated.Result?.SteamId64);
        Assert.Equal([570], updated.Result?.AppIds);
        Assert.Single(
            _activity.Entries,
            entry => entry.Category == "steam-settings" && entry.Action == "target-updated"
        );
    }

    [Fact]
    public async Task UpdateTargetFailsWhenRowDisappeared()
    {
        var service = Service(targets: new RacingTargetRepository());

        _streamers.Items.Add(new SteamStreamer { Id = 1, TwitchLogin = "streamer" });
        _targets.Items.Add(
            new SteamTarget
            {
                Id = 1,
                StreamerId = 1,
                SteamId64 = "76561197960287930",
            }
        );

        var result = await service.UpdateTargetAsync(
            1,
            new SteamTargetRequest("76561197960287930"),
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
    }

    [Fact]
    public async Task CreateTargetSchedulesBackgroundInviteEvenWhenDisabled()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var service = Service();
        var streamer = await _streamers.AddAsync(
            new SteamStreamer { TwitchLogin = "streamer" },
            cancellationToken
        );

        var created = await service.CreateTargetAsync(
            streamer.Id,
            new SteamTargetRequest("76561197960287930", IsEnabled: false),
            cancellationToken
        );

        Assert.True(created.Success);
        Assert.Equal(
            "76561197960287930",
            await _session.FirstInviteCall.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                cancellationToken
            )
        );
        await WaitForActivityAsync(
            entry =>
                entry.Action == "target-friend-invite"
                && entry.Outcome == BusinessActivityOutcome.Succeeded,
            cancellationToken
        );
    }

    [Fact]
    public async Task UpdateTargetInvitesOnlyWhenSteamIdChanges()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var streamer = await _streamers.AddAsync(
            new SteamStreamer { TwitchLogin = "streamer" },
            cancellationToken
        );
        var target = await _targets.AddAsync(
            new SteamTarget
            {
                StreamerId = streamer.Id,
                SteamId64 = "76561197960287930",
                AppIds = [730],
            },
            cancellationToken
        );
        var service = Service();

        var sameId = await service.UpdateTargetAsync(
            target.Id,
            new SteamTargetRequest(
                "76561197960287930",
                DiscordUserId: "user",
                AppIds: [570],
                IsEnabled: false
            ),
            cancellationToken
        );

        Assert.True(sameId.Success);

        var changed = await service.UpdateTargetAsync(
            target.Id,
            new SteamTargetRequest(
                "76561197960287931",
                DiscordUserId: "user",
                AppIds: [570],
                IsEnabled: false
            ),
            cancellationToken
        );

        Assert.True(changed.Success);
        Assert.Equal(
            "76561197960287931",
            await _session.FirstInviteCall.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                cancellationToken
            )
        );
        Assert.Equal(["76561197960287931"], _session.InviteFriendCalls);
    }

    [Fact]
    public async Task AutoInviteOfflineDoesNotBreakTargetCreation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        _session.InviteFriendResult = SteamFriendInviteResult.Failed(
            "MARS.Steam не подключён к Steam, запрос в друзья не отправлен."
        );
        var service = Service();
        var streamer = await _streamers.AddAsync(
            new SteamStreamer { TwitchLogin = "streamer" },
            cancellationToken
        );

        var created = await service.CreateTargetAsync(
            streamer.Id,
            new SteamTargetRequest("76561197960287930"),
            cancellationToken
        );

        Assert.True(created.Success);
        await _session.FirstInviteCall.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        await WaitForActivityAsync(
            entry =>
                entry.Action == "target-friend-invite"
                && entry.Outcome == BusinessActivityOutcome.Rejected,
            cancellationToken
        );
    }

    [Fact]
    public async Task AutoInviteExceptionDoesNotBreakTargetUpdate()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var streamer = await _streamers.AddAsync(
            new SteamStreamer { TwitchLogin = "streamer" },
            cancellationToken
        );
        var target = await _targets.AddAsync(
            new SteamTarget { StreamerId = streamer.Id, SteamId64 = "76561197960287930" },
            cancellationToken
        );
        _session.InviteFriendException = new InvalidOperationException("Steam недоступен");
        var service = Service();

        var updated = await service.UpdateTargetAsync(
            target.Id,
            new SteamTargetRequest("76561197960287931"),
            cancellationToken
        );

        Assert.True(updated.Success);
        await _session.FirstInviteCall.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        await WaitForActivityAsync(
            entry =>
                entry.Action == "target-friend-invite"
                && entry.Outcome == BusinessActivityOutcome.Failed,
            cancellationToken
        );
    }

    [Fact]
    public async Task CreateTargetDoesNotWaitForSlowInvite()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var gate = new TaskCompletionSource<SteamFriendInviteResult>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        _session.OnInviteFriend = (_, _) => gate.Task;
        var service = Service();
        var streamer = await _streamers.AddAsync(
            new SteamStreamer { TwitchLogin = "streamer" },
            cancellationToken
        );

        var created = await service.CreateTargetAsync(
            streamer.Id,
            new SteamTargetRequest("76561197960287930"),
            cancellationToken
        );

        Assert.True(created.Success);
        Assert.False(gate.Task.IsCompleted);

        gate.TrySetResult(SteamFriendInviteResult.Ok("Запрос в друзья отправлен."));
        await WaitForActivityAsync(
            entry =>
                entry.Action == "target-friend-invite"
                && entry.Outcome == BusinessActivityOutcome.Succeeded,
            cancellationToken
        );
    }

    [Fact]
    public async Task AutoInviteCancellationDoesNotBreakTargetCreation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        _session.OnInviteFriend = (_, _) =>
            Task.FromException<SteamFriendInviteResult>(
                new OperationCanceledException("Steam не ответил")
            );
        var service = Service();
        var streamer = await _streamers.AddAsync(
            new SteamStreamer { TwitchLogin = "streamer" },
            cancellationToken
        );

        var created = await service.CreateTargetAsync(
            streamer.Id,
            new SteamTargetRequest("76561197960287930"),
            cancellationToken
        );

        Assert.True(created.Success);
        await WaitForActivityAsync(
            entry =>
                entry.Action == "target-friend-invite"
                && entry.Outcome == BusinessActivityOutcome.Failed
                && entry.ActorType == "system",
            cancellationToken
        );
    }

    [Fact]
    public async Task InviteTargetLogsSessionExceptionAsFailure()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var target = await _targets.AddAsync(
            new SteamTarget { StreamerId = 1, SteamId64 = "76561197960287930" },
            cancellationToken
        );
        _session.InviteFriendException = new InvalidOperationException("Steam недоступен");
        var logger = new RecordingLogger<SteamSettingsService>();

        var result = await Service(logger: logger).InviteTargetAsync(target.Id, cancellationToken);

        Assert.False(result.Success);
        Assert.Equal("Не удалось отправить запрос в друзья.", result.ErrorMessage);
        var entry = Assert.Single(_activity.Entries, item => item.Action == "target-friend-invite");
        Assert.Equal(BusinessActivityOutcome.Failed, entry.Outcome);
        Assert.Equal(BusinessActivityLevel.Error, entry.Level);
        Assert.Equal("admin", entry.ActorType);
        Assert.Equal("1", entry.SubjectId);
        Assert.Contains(logger.Levels, level => level == LogLevel.Warning);
        Assert.Contains(
            logger.Messages,
            message =>
                message.Contains(
                    "Не удалось отправить запрос в друзья Steam для цели",
                    StringComparison.Ordinal
                )
        );
    }

    [Fact]
    public async Task InviteTargetPropagatesCancellation()
    {
        var target = await _targets.AddAsync(
            new SteamTarget { StreamerId = 1, SteamId64 = "76561197960287930" },
            TestContext.Current.CancellationToken
        );
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        _session.OnInviteFriend = (_, token) => Task.FromCanceled<SteamFriendInviteResult>(token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Service().InviteTargetAsync(target.Id, cancellation.Token)
        );

        Assert.DoesNotContain(_activity.Entries, entry => entry.Action == "target-friend-invite");
    }

    [Fact]
    public async Task DeleteTargetReportsMissing()
    {
        var service = Service();

        Assert.False(
            (await service.DeleteTargetAsync(7, TestContext.Current.CancellationToken)).Success
        );

        _targets.Items.Add(
            new SteamTarget
            {
                Id = 7,
                StreamerId = 1,
                SteamId64 = "76561197960287930",
            }
        );

        Assert.True(
            (await service.DeleteTargetAsync(7, TestContext.Current.CancellationToken)).Success
        );
        Assert.Single(
            _activity.Entries,
            entry => entry.Category == "steam-settings" && entry.Action == "target-deleted"
        );
    }

    private async Task WaitForActivityAsync(
        Func<BusinessActivity, bool> predicate,
        CancellationToken cancellationToken
    )
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);

        while (!_activity.Entries.Any(predicate))
        {
            Assert.True(DateTime.UtcNow < deadline, "Фоновая активность не появилась за 5 секунд.");
            await Task.Delay(10, cancellationToken);
        }
    }

    private SteamSettingsService Service(
        MARS.Steam.Application.Ports.ISteamStreamerRepository? streamers = null,
        MARS.Steam.Application.Ports.ISteamTargetRepository? targets = null,
        ILogger<SteamSettingsService>? logger = null
    ) =>
        new(
            _accounts,
            streamers ?? _streamers,
            targets ?? _targets,
            _profiles,
            _session,
            _serviceSettings,
            new FixedTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)),
            _activity,
            logger ?? NullLogger<SteamSettingsService>.Instance
        );

    /// <summary>Репозиторий, у которого чтение находит строку, а запись — уже нет.</summary>
    private sealed class RacingStreamerRepository
        : MARS.Steam.Application.Ports.ISteamStreamerRepository
    {
        public Task<IReadOnlyList<SteamStreamer>> ListAsync(
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<SteamStreamer>>([]);

        public Task<SteamStreamer?> GetAsync(
            long id,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<SteamStreamer?>(new SteamStreamer { Id = id });

        public Task<SteamStreamer> AddAsync(
            SteamStreamer streamer,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(streamer);

        public Task<bool> UpdateAsync(
            SteamStreamer streamer,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(false);

        public Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }

    /// <summary>Цель, которая исчезает между чтением и записью.</summary>
    private sealed class RacingTargetRepository
        : MARS.Steam.Application.Ports.ISteamTargetRepository
    {
        public Task<IReadOnlyList<SteamTarget>> ListEnabledAsync(
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<SteamTarget>>([]);

        public Task<SteamTarget?> GetAsync(
            long id,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<SteamTarget?>(new SteamTarget { Id = id, StreamerId = 1 });

        public Task<SteamTarget> AddAsync(
            SteamTarget target,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(target);

        public Task<bool> UpdateAsync(
            SteamTarget target,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(false);

        public Task<bool> DeleteAsync(long id, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }
}
