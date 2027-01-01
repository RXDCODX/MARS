using MARS.Shared.Constants.Steam;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using MARS.Steam.Application.Services;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Infrastructure.Steam;
using MARS.Steam.Infrastructure.Workers;
using MARS.Steam.Tests.Fakes;
using Microsoft.Extensions.Logging;

namespace MARS.Steam.Tests;

/// <summary>
/// Фоновый цикл: вход, отказ без повторов, обновление аккаунта и опрос presence.
/// </summary>
public sealed class SteamPresenceWorkerTests
{
    private readonly FakeSteamSession _session = new();
    private readonly InMemoryAccountRepository _accounts = new();
    private readonly InMemoryTargetRepository _targets = new();
    private readonly RecordingPresenceProcessor _processor = new();
    private readonly RecordingInviteProcessor _inviteProcessor = new();
    private readonly RecordingStateNotifier _notifier = new();
    private readonly SteamConnectionState _connectionState = new();
    private readonly FixedTimeProvider _time = new(
        new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)
    );
    private readonly RecordingActivityLogger _activity = new();
    private readonly RecordingLogger<SteamPresenceWorker> _logger = new();

    [Fact]
    public async Task RunWithoutAccountReportsFailure()
    {
        var started = await Worker().RunOnceAsync(TestContext.Current.CancellationToken);

        Assert.False(started);
        Assert.Contains(
            "не подключена",
            _connectionState.LastError ?? string.Empty,
            StringComparison.Ordinal
        );
        Assert.Equal(0, _session.LogOnCalls);
        Assert.Contains(
            _activity.Entries,
            entry =>
                entry.Category == "steam-account"
                && entry.Action == "logon-failed"
                && entry.Outcome == MARS.Shared.Kernel.Observability.BusinessActivityOutcome.Failed
        );
    }

    [Fact]
    public async Task RunWithoutTokenReportsFailure()
    {
        _accounts.Account = new SteamAccount { Id = 1, AccountName = "mars" };

        var started = await Worker().RunOnceAsync(TestContext.Current.CancellationToken);

        Assert.False(started);
        Assert.Equal(0, _session.LogOnCalls);
        Assert.Contains(
            _activity.Entries,
            entry =>
                entry.Category == "steam-account"
                && entry.Action == "logon-failed"
                && entry.Outcome == MARS.Shared.Kernel.Observability.BusinessActivityOutcome.Failed
        );
    }

    [Fact]
    public async Task ReLoginRequiredIsNotRetriedUntilTokenChanges()
    {
        _accounts.Account = new SteamAccount
        {
            Id = 1,
            AccountName = "mars",
            RefreshToken = "old-token",
        };
        _session.LogOnResult = SteamLogonResult.ReLoginRequired("Войдите заново");

        var worker = Worker();

        Assert.False(await worker.RunOnceAsync(TestContext.Current.CancellationToken));
        Assert.False(await worker.RunOnceAsync(TestContext.Current.CancellationToken));

        Assert.Equal(1, _session.LogOnCalls);
        Assert.Equal("Войдите заново", _accounts.Account.LastError);
        Assert.Single(_notifier.Accounts);
        Assert.Contains(
            _activity.Entries,
            entry =>
                entry.Action == "logon-failed"
                && entry.Outcome == MARS.Shared.Kernel.Observability.BusinessActivityOutcome.Failed
        );

        // Смена токена из UI снимает запрет: следующая попытка входа выполняется.
        _accounts.Account.RefreshToken = "new-token";
        _session.LogOnResult = SteamLogonResult.Ok();
        _session.IsConnected = true;

        var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            worker.RunOnceAsync(cancellation.Token)
        );
    }

    [Fact]
    public async Task TransientFailureIsRetried()
    {
        _accounts.Account = new SteamAccount
        {
            Id = 1,
            AccountName = "mars",
            RefreshToken = "token",
        };
        _session.LogOnResult = SteamLogonResult.Failed("Нет связи");

        Assert.False(await Worker().RunOnceAsync(TestContext.Current.CancellationToken));
        Assert.False(await Worker().RunOnceAsync(TestContext.Current.CancellationToken));

        Assert.Equal(2, _session.LogOnCalls);
    }

    [Fact]
    public async Task SuccessfulRunUpdatesAccountAndPollsPresence()
    {
        _accounts.Account = new SteamAccount
        {
            Id = 1,
            AccountName = "mars",
            RefreshToken = "token",
        };
        _targets.Items.Add(
            new SteamTarget
            {
                Id = 1,
                StreamerId = 1,
                SteamId64 = "76561197960287930",
                AppIds = [730],
            }
        );
        _session.Presences =
        [
            new MARS.Steam.Application.Models.SteamPresence("76561197960287930", 730, "55"),
        ];

        using var cancellation = new CancellationTokenSource();
        _processor.OnProcess = cancellation.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Worker().RunOnceAsync(cancellation.Token)
        );

        var account = _accounts.Account!;

        Assert.Equal("76561197960287930", account.SteamId64);
        Assert.Equal("mars", account.AccountName);
        Assert.NotNull(account.LastLogonAtUtc);
        Assert.Null(account.LastError);
        Assert.Equal(1, _processor.Calls);
        Assert.Single(_notifier.Accounts);
        Assert.Contains(
            _activity.Entries,
            entry =>
                entry.Action == "logon"
                && entry.Outcome
                    == MARS.Shared.Kernel.Observability.BusinessActivityOutcome.Succeeded
        );
        Assert.False(_session.IsConnected);
    }

    [Fact]
    public async Task ReplacedSessionParksUntilTokenChanges()
    {
        _accounts.Account = new SteamAccount
        {
            Id = 1,
            AccountName = "mars",
            RefreshToken = "token",
        };
        _session.OnLogOn = () =>
        {
            _session.IsConnected = false;
            _session.IsSessionReplaced = true;
        };

        var worker = Worker();

        Assert.False(await worker.RunOnceAsync(TestContext.Current.CancellationToken));

        Assert.Equal(1, _session.LogOnCalls);
        Assert.Contains(
            "заменена",
            _accounts.Account.LastError ?? string.Empty,
            StringComparison.Ordinal
        );
        Assert.Contains(
            "заменена",
            _connectionState.LastError ?? string.Empty,
            StringComparison.Ordinal
        );

        // Тот же токен больше не пробуем: вход только после смены токена.
        Assert.False(await worker.RunOnceAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, _session.LogOnCalls);

        _accounts.Account.RefreshToken = "new-token";
        _session.IsSessionReplaced = false;
        _session.IsConnected = true;
        _session.OnLogOn = null;

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            worker.RunOnceAsync(cancellation.Token)
        );

        Assert.Equal(2, _session.LogOnCalls);
    }

    [Fact]
    public async Task LateSessionReplacementIsParkedOnNextRun()
    {
        _accounts.Account = new SteamAccount
        {
            Id = 1,
            AccountName = "mars",
            RefreshToken = "token",
        };

        var worker = Worker();
        using var cancellation = new CancellationTokenSource();

        // Обрыв случился, но LoggedOffCallback пришёл после проверки в опросе:
        // первый прогон завершается отменой, а флаг остаётся на сессии.
        _session.OnLogOn = () =>
        {
            _session.IsSessionReplaced = true;
            cancellation.Cancel();
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            worker.RunOnceAsync(cancellation.Token)
        );

        _session.OnLogOn = null;

        Assert.False(await worker.RunOnceAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, _session.LogOnCalls);
        Assert.Contains(
            "заменена",
            _connectionState.LastError ?? string.Empty,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task FirstTickPublishesTargetState()
    {
        _targets.Items.Add(Target());

        await Worker().PollTickAsync(TestContext.Current.CancellationToken);

        var state = Assert.Single(_notifier.States);
        Assert.Equal(1, state.TargetId);
        Assert.Equal(SteamTargetStatus.NotFriend, state.Status);
    }

    [Fact]
    public async Task TargetAcceptedFriendPublishesNewState()
    {
        _targets.Items.Add(Target());
        var worker = Worker();

        await worker.PollTickAsync(TestContext.Current.CancellationToken);
        _session.AddFriend("76561197960287930");
        await worker.PollTickAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, _notifier.States.Count);
        Assert.Equal(SteamTargetStatus.NotFriend, _notifier.States[0].Status);
        Assert.Equal(SteamTargetStatus.NotInLobby, _notifier.States[1].Status);
    }

    [Fact]
    public async Task UnchangedStatusIsNotRepublishedOnNextTick()
    {
        _targets.Items.Add(Target());
        _session.AddFriend("76561197960287930");
        var worker = Worker();

        await worker.PollTickAsync(TestContext.Current.CancellationToken);
        await worker.PollTickAsync(TestContext.Current.CancellationToken);

        var state = Assert.Single(_notifier.States);
        Assert.Equal(SteamTargetStatus.NotInLobby, state.Status);
    }

    [Fact]
    public async Task CheckChangeWithSameStatusIsPublished()
    {
        _targets.Items.Add(Target());
        _session.AddFriend("76561197960287930");
        _session.PresenceSnapshots["76561197960287930"] = new SteamPresenceSnapshot(
            false,
            false,
            0
        );
        var worker = Worker();

        await worker.PollTickAsync(TestContext.Current.CancellationToken);

        Assert.Single(_notifier.States);
        Assert.Equal(SteamTargetCheckConstants.PresenceMissingCode, _notifier.States[0].Check.Code);

        _session.PresenceSnapshots["76561197960287930"] = new SteamPresenceSnapshot(true, true, 0);
        await worker.PollTickAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, _notifier.States.Count);
        Assert.Equal(SteamTargetStatus.NotInLobby, _notifier.States[1].Status);
        Assert.Equal(SteamTargetCheckConstants.OkCode, _notifier.States[1].Check.Code);
    }

    [Fact]
    public async Task PollTickPassesPendingInvitesToProcessor()
    {
        _targets.Items.Add(Target());
        _session.PendingInvites.Add(new SteamIncomingInvite("76561197960287930", 730, "55", null));

        await Worker().PollTickAsync(TestContext.Current.CancellationToken);

        var batch = Assert.Single(_inviteProcessor.Batches);
        var invite = Assert.Single(batch);
        Assert.Equal("55", invite.LobbyId);
        Assert.Empty(_session.PendingInvites);
    }

    [Fact]
    public async Task PollTickDrainsInvitesEvenWithoutEnabledTargets()
    {
        _session.PendingInvites.Add(new SteamIncomingInvite("76561197960287930", 730, "55", null));

        await Worker().PollTickAsync(TestContext.Current.CancellationToken);

        var batch = Assert.Single(_inviteProcessor.Batches);
        Assert.Single(batch);
        Assert.Empty(_session.PendingInvites);
    }

    [Fact]
    public async Task InviteProcessorFailureDoesNotStopTickOrStatePublishing()
    {
        _targets.Items.Add(Target());
        _session.AddFriend("76561197960287930");
        _session.PendingInvites.Add(new SteamIncomingInvite("76561197960287930", 730, "55", null));
        _inviteProcessor.Exception = new InvalidOperationException("БД недоступна");

        await Worker().PollTickAsync(TestContext.Current.CancellationToken);

        var state = Assert.Single(_notifier.States);
        Assert.Equal(1, state.TargetId);
        Assert.Contains(_logger.Levels, level => level == LogLevel.Error);
    }

    [Fact]
    public async Task InviteProcessorCancellationIsPropagated()
    {
        _targets.Items.Add(Target());
        _session.AddFriend("76561197960287930");
        _session.PendingInvites.Add(new SteamIncomingInvite("76561197960287930", 730, "55", null));
        _inviteProcessor.Exception = new OperationCanceledException();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Worker().PollTickAsync(TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task RemovedTargetIsNotPublishedAndRepublishesAfterReturn()
    {
        _targets.Items.Add(Target());
        var worker = Worker();

        await worker.PollTickAsync(TestContext.Current.CancellationToken);
        _targets.Items.Clear();
        await worker.PollTickAsync(TestContext.Current.CancellationToken);

        Assert.Single(_notifier.States);

        _targets.Items.Add(Target());
        await worker.PollTickAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, _notifier.States.Count);
    }

    [Fact]
    public async Task ReconnectRepublishesTargetStates()
    {
        _accounts.Account = new SteamAccount
        {
            Id = 1,
            AccountName = "mars",
            RefreshToken = "token",
        };
        _targets.Items.Add(Target());
        _session.AddFriend("76561197960287930");
        var worker = Worker();

        using var first = new CancellationTokenSource();
        _notifier.OnTargetState = first.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            worker.RunOnceAsync(first.Token)
        );

        Assert.Single(_notifier.States);

        _session.IsConnected = true;
        using var second = new CancellationTokenSource();
        _notifier.OnTargetState = second.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            worker.RunOnceAsync(second.Token)
        );

        Assert.Equal(2, _notifier.States.Count);
        Assert.All(
            _notifier.States,
            state => Assert.Equal(SteamTargetStatus.NotInLobby, state.Status)
        );
    }

    [Fact]
    public async Task RealProcessorAndWorkerPublishEachLobbyTransitionOnce()
    {
        _targets.Items.Add(
            new SteamTarget
            {
                Id = 1,
                StreamerId = 1,
                SteamId64 = "76561197960287930",
                AppIds = [730],
                Streamer = new SteamStreamer { Id = 1, TwitchLogin = "streamer" },
            }
        );
        _session.AddFriend("76561197960287930");
        var processor = new SteamPresenceProcessor(
            _targets,
            new StubMessageSender(),
            new StubAppNameResolver(),
            new StubLobbyDetails(),
            new InMemoryOutboundRateLimiter(),
            _activity,
            _time,
            new RecordingLogger<SteamPresenceProcessor>()
        );
        var worker = Worker(processor);
        var ct = TestContext.Current.CancellationToken;

        _session.Presences = [new SteamPresence("76561197960287930", 730, "55")];
        await worker.PollTickAsync(ct);

        Assert.Single(_notifier.States);
        Assert.Equal(SteamTargetStatus.InLobby, _notifier.States[0].Status);

        _time.Now = _time.Now.AddSeconds(30);
        _session.Presences = [new SteamPresence("76561197960287930", 0, null)];
        await worker.PollTickAsync(ct);

        Assert.Equal(2, _notifier.States.Count);
        Assert.Equal(SteamTargetStatus.NotInLobby, _notifier.States[1].Status);

        _time.Now = _time.Now.AddSeconds(30);
        _session.Presences = [new SteamPresence("76561197960287930", 730, "56")];
        await worker.PollTickAsync(ct);

        Assert.Equal(3, _notifier.States.Count);
        Assert.Equal(SteamTargetStatus.InLobby, _notifier.States[2].Status);
    }

    [Fact]
    public async Task ExecuteLoopRunsUntilStopped()
    {
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _accounts.OnGet = () => reached.TrySetResult();

        var worker = Worker();
        using var stopping = new CancellationTokenSource();

        await worker.StartAsync(stopping.Token);
        await reached.Task.WaitAsync(TestContext.Current.CancellationToken);
        await stopping.CancelAsync();
        await worker.StopAsync(TestContext.Current.CancellationToken);

        Assert.Contains(
            "не подключена",
            _connectionState.LastError ?? string.Empty,
            StringComparison.Ordinal
        );
        Assert.False(_connectionState.Connected);
    }

    private SteamPresenceWorker Worker(ISteamPresenceProcessor? processor = null) =>
        new(
            _session,
            _accounts,
            _targets,
            processor ?? _processor,
            _inviteProcessor,
            new SteamTargetStateFactory(_session),
            _notifier,
            _connectionState,
            _time,
            _activity,
            _logger
        );

    private sealed class StubMessageSender : ISteamMessageSender
    {
        public Task<bool?> IsUserInVoiceAsync(
            string guildId,
            string discordUserId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<bool?>(false);

        public Task SendDiscordAsync(
            string channelId,
            string message,
            CancellationToken cancellationToken = default
        ) => Task.CompletedTask;

        public Task SendTwitchAsync(
            string twitchLogin,
            string message,
            CancellationToken cancellationToken = default
        ) => Task.CompletedTask;
    }

    private sealed class StubAppNameResolver : ISteamAppNameResolver
    {
        public Task<string?> ResolveAsync(
            int appId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<string?>("Counter-Strike 2");
    }

    private sealed class StubLobbyDetails : ISteamLobbyDetailsProvider
    {
        public Task<SteamLobbyDetails?> GetAsync(
            int appId,
            string lobbyId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<SteamLobbyDetails?>(null);
    }

    private static SteamTarget Target() =>
        new()
        {
            Id = 1,
            StreamerId = 1,
            SteamId64 = "76561197960287930",
            AppIds = [730],
        };
}
