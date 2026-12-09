using MARS.Discord.Application.Models;
using MARS.Discord.Infrastructure.Services.Gateway;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Сборка пары <c>VOICE_STATE_UPDATE</c> + <c>VOICE_SERVER_UPDATE</c> и кэш
/// voice-сессий Discord.
///
/// Проверяется то, что раньше жило в <see cref="DiscordGatewayService"/> и не
/// было покрыто: события приходят в любом порядке, чужие события игнорируются,
/// таймаут и отмена не оставляют записей, а параллельный вход не подменяет уже
/// идущее ожидание. Живой Discord здесь не нужен.
/// </summary>
public class VoiceJoinCoordinatorTests
{
    private const ulong GuildId = 7;
    private const ulong ChannelId = 99;
    private const string SessionId = "session-1";
    private const string Endpoint = "endpoint-1";
    private const string Token = "token-1";

    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ShortTimeout = TimeSpan.FromMilliseconds(50);

    [Fact]
    public async Task VoiceStateThenVoiceServerCompletesJoin()
    {
        var coordinator = new VoiceJoinCoordinator();
        var sends = new SendCounter();
        var join = coordinator.JoinAsync(
            GuildId,
            ChannelId,
            sends.Send,
            WaitTimeout,
            TestContext.Current.CancellationToken
        );

        coordinator.ObserveVoiceState(GuildId, ChannelId, SessionId);
        coordinator.ObserveVoiceServer(GuildId, Endpoint, Token);

        var result = await join;

        Assert.Equal(VoiceJoinCoordinator.VoiceJoinStatus.Joined, result.Status);
        Assert.Equal(1, sends.Count);
        Assert.Equal(
            new DiscordVoiceSession(GuildId, ChannelId, SessionId, Token, Endpoint),
            result.Session
        );
        Assert.Equal(0, coordinator.PendingJoinCount);
    }

    [Fact]
    public async Task VoiceServerThenVoiceStateCompletesJoin()
    {
        var coordinator = new VoiceJoinCoordinator();
        var join = coordinator.JoinAsync(
            GuildId,
            ChannelId,
            new SendCounter().Send,
            WaitTimeout,
            TestContext.Current.CancellationToken
        );

        coordinator.ObserveVoiceServer(GuildId, Endpoint, Token);
        coordinator.ObserveVoiceState(GuildId, ChannelId, SessionId);

        var result = await join;

        Assert.Equal(VoiceJoinCoordinator.VoiceJoinStatus.Joined, result.Status);
        Assert.Equal(SessionId, result.Session?.SessionId);
    }

    /// <summary>
    /// Событие другого канала (включая выход с channel_id = null) или другой
    /// гильдии не должно завершать ожидание чужой сессией.
    /// </summary>
    [Fact]
    public async Task ForeignChannelAndGuildEventsAreIgnored()
    {
        var coordinator = new VoiceJoinCoordinator();
        var join = coordinator.JoinAsync(
            GuildId,
            ChannelId,
            new SendCounter().Send,
            WaitTimeout,
            TestContext.Current.CancellationToken
        );

        coordinator.ObserveVoiceState(GuildId, ChannelId + 1, "foreign-session");
        coordinator.ObserveVoiceState(GuildId, null, "left-session");
        coordinator.ObserveVoiceState(GuildId + 1, ChannelId, "other-guild-session");
        coordinator.ObserveVoiceServer(GuildId + 1, "foreign-endpoint", "foreign-token");
        coordinator.ObserveVoiceServer(GuildId, null, Token);

        Assert.False(join.IsCompleted);

        coordinator.ObserveVoiceState(GuildId, ChannelId, SessionId);
        coordinator.ObserveVoiceServer(GuildId, Endpoint, Token);

        var result = await join;

        Assert.Equal(VoiceJoinCoordinator.VoiceJoinStatus.Joined, result.Status);
        Assert.Equal(SessionId, result.Session?.SessionId);
    }

    [Fact]
    public async Task TimeoutReturnsNullAndRemovesWaiter()
    {
        var coordinator = new VoiceJoinCoordinator();

        var result = await coordinator.JoinAsync(
            GuildId,
            ChannelId,
            new SendCounter().Send,
            ShortTimeout,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(VoiceJoinCoordinator.VoiceJoinStatus.TimedOut, result.Status);
        Assert.Null(result.Session);
        Assert.Equal(0, coordinator.PendingJoinCount);
    }

    /// <summary>
    /// В пределах 30 секунд повторный вход берёт сессию из кэша и не отправляет
    /// op 4 заново: Discord не любит лишние voice-подключения, а token ещё жив.
    /// </summary>
    [Fact]
    public async Task CachedSessionSkipsNewJoinRequest()
    {
        var coordinator = new VoiceJoinCoordinator();
        var sends = new SendCounter();
        var first = coordinator.JoinAsync(
            GuildId,
            ChannelId,
            sends.Send,
            WaitTimeout,
            TestContext.Current.CancellationToken
        );
        coordinator.ObserveVoiceState(GuildId, ChannelId, SessionId);
        coordinator.ObserveVoiceServer(GuildId, Endpoint, Token);
        var firstResult = await first;

        var second = await coordinator.JoinAsync(
            GuildId,
            ChannelId,
            sends.Send,
            WaitTimeout,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(VoiceJoinCoordinator.VoiceJoinStatus.AlreadyJoined, second.Status);
        Assert.Equal(firstResult.Session, second.Session);
        Assert.Equal(1, sends.Count);
    }

    [Fact]
    public async Task ExpiredCacheStartsNewJoinRequest()
    {
        var time = new FakeTimeProvider();
        var coordinator = new VoiceJoinCoordinator(time);
        var sends = new SendCounter();
        var first = coordinator.JoinAsync(
            GuildId,
            ChannelId,
            sends.Send,
            WaitTimeout,
            TestContext.Current.CancellationToken
        );
        coordinator.ObserveVoiceState(GuildId, ChannelId, SessionId);
        coordinator.ObserveVoiceServer(GuildId, Endpoint, Token);
        await first;

        time.Advance(TimeSpan.FromSeconds(31));

        var second = coordinator.JoinAsync(
            GuildId,
            ChannelId,
            sends.Send,
            WaitTimeout,
            TestContext.Current.CancellationToken
        );
        coordinator.ObserveVoiceState(GuildId, ChannelId, "session-2");
        coordinator.ObserveVoiceServer(GuildId, Endpoint, Token);

        var result = await second;

        Assert.Equal(VoiceJoinCoordinator.VoiceJoinStatus.Joined, result.Status);
        Assert.Equal("session-2", result.Session?.SessionId);
        Assert.Equal(2, sends.Count);
    }

    /// <summary>
    /// Пока идёт вход в канал, второй вход в другой канал той же гильдии
    /// отклоняется сразу. Раньше он молча подменял ожидание, и первый
    /// вызывающий гарантированно получал таймаут.
    /// </summary>
    [Fact]
    public async Task JoinInAnotherChannelIsRejectedWhileJoinIsPending()
    {
        var coordinator = new VoiceJoinCoordinator();
        var firstSends = new SendCounter();
        var rejectedSends = new SendCounter();
        var first = coordinator.JoinAsync(
            GuildId,
            ChannelId,
            firstSends.Send,
            WaitTimeout,
            TestContext.Current.CancellationToken
        );

        var rejected = await coordinator.JoinAsync(
            GuildId,
            ChannelId + 1,
            rejectedSends.Send,
            WaitTimeout,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(VoiceJoinCoordinator.VoiceJoinStatus.Rejected, rejected.Status);
        Assert.Null(rejected.Session);
        Assert.Equal(0, rejectedSends.Count);
        Assert.Equal(1, coordinator.PendingJoinCount);

        coordinator.ObserveVoiceState(GuildId, ChannelId, SessionId);
        coordinator.ObserveVoiceServer(GuildId, Endpoint, Token);
        var firstResult = await first;

        Assert.Equal(VoiceJoinCoordinator.VoiceJoinStatus.Joined, firstResult.Status);
        Assert.Equal(1, firstSends.Count);
    }

    /// <summary>
    /// Два параллельных вызова для одного канала делят одно ожидание: op 4
    /// отправляется один раз, а оба вызывающих получают одну сессию.
    /// </summary>
    [Fact]
    public async Task SameChannelJoinsShareOneRequest()
    {
        var coordinator = new VoiceJoinCoordinator();
        var sends = new SendCounter();
        var first = coordinator.JoinAsync(
            GuildId,
            ChannelId,
            sends.Send,
            WaitTimeout,
            TestContext.Current.CancellationToken
        );
        var second = coordinator.JoinAsync(
            GuildId,
            ChannelId,
            sends.Send,
            WaitTimeout,
            TestContext.Current.CancellationToken
        );
        Assert.Equal(1, coordinator.PendingJoinCount);

        coordinator.ObserveVoiceState(GuildId, ChannelId, SessionId);
        coordinator.ObserveVoiceServer(GuildId, Endpoint, Token);

        var results = await Task.WhenAll(first, second);

        Assert.All(
            results,
            result => Assert.Equal(VoiceJoinCoordinator.VoiceJoinStatus.Joined, result.Status)
        );
        Assert.Equal(1, sends.Count);
        Assert.Equal(0, coordinator.PendingJoinCount);
    }

    [Fact]
    public async Task CancellationRemovesWaiter()
    {
        var coordinator = new VoiceJoinCoordinator();
        using var cancellation = new CancellationTokenSource();
        var join = coordinator.JoinAsync(
            GuildId,
            ChannelId,
            new SendCounter().Send,
            WaitTimeout,
            cancellation.Token
        );

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await join);
        Assert.Equal(0, coordinator.PendingJoinCount);
    }

    /// <summary>
    /// <summary>
    /// Выход из канала чистит кэш: следующий вход обязан снова отправить
    /// op 4, иначе бот попытался бы использовать протухшие token/endpoint.
    /// </summary>
    [Fact]
    public async Task ClearSessionForcesNewJoinRequest()
    {
        var coordinator = new VoiceJoinCoordinator();
        var sends = new SendCounter();
        await JoinAndObserveAsync(coordinator, GuildId, ChannelId, SessionId, sends);

        coordinator.ClearSession(GuildId);

        await JoinAndObserveAsync(coordinator, GuildId, ChannelId, "session-2", sends);

        Assert.Equal(2, sends.Count);
    }

    /// <summary>
    /// Переподключение gateway сбрасывает кэш всех гильдий: каждый вход после
    /// этого снова идёт через op 4.
    /// </summary>
    [Fact]
    public async Task ClearAllSessionsForcesNewJoinRequestForEveryGuild()
    {
        var coordinator = new VoiceJoinCoordinator();
        var sends = new SendCounter();
        await JoinAndObserveAsync(coordinator, GuildId, ChannelId, SessionId, sends);
        await JoinAndObserveAsync(coordinator, GuildId + 1, ChannelId, "session-2", sends);

        coordinator.ClearAllSessions();

        await JoinAndObserveAsync(coordinator, GuildId, ChannelId, "session-3", sends);
        await JoinAndObserveAsync(coordinator, GuildId + 1, ChannelId, "session-4", sends);

        Assert.Equal(4, sends.Count);
    }

    /// <summary>
    /// Последняя сессия переживает 30-секундный кэш входа: пока бот в канале,
    /// Discord не отзывает токен, и после переподключения узла её нужно
    /// передать новой сессии, не выходя из канала. Сбрасывает её только явный
    /// выход.
    /// </summary>
    [Fact]
    public async Task LastSessionSurvivesShortCacheExpiryUntilCleared()
    {
        var time = new FakeTimeProvider();
        var coordinator = new VoiceJoinCoordinator(time);
        var joins = new SendCounter();
        var join = coordinator.JoinAsync(
            GuildId,
            ChannelId,
            joins.Send,
            WaitTimeout,
            TestContext.Current.CancellationToken
        );
        coordinator.ObserveVoiceState(GuildId, ChannelId, SessionId);
        coordinator.ObserveVoiceServer(GuildId, Endpoint, Token);
        await join;

        time.Advance(TimeSpan.FromSeconds(31));

        var last = coordinator.GetLastSession(GuildId);
        Assert.NotNull(last);
        Assert.Equal(SessionId, last.SessionId);
        Assert.Equal(Token, last.Token);
        Assert.Equal(Endpoint, last.Endpoint);

        coordinator.ClearSession(GuildId);

        Assert.Null(coordinator.GetLastSession(GuildId));
    }

    private static async Task JoinAndObserveAsync(
        VoiceJoinCoordinator coordinator,
        ulong guildId,
        ulong channelId,
        string sessionId,
        SendCounter sends
    )
    {
        var join = coordinator.JoinAsync(
            guildId,
            channelId,
            sends.Send,
            WaitTimeout,
            TestContext.Current.CancellationToken
        );
        coordinator.ObserveVoiceState(guildId, channelId, sessionId);
        coordinator.ObserveVoiceServer(guildId, Endpoint, Token);

        var result = await join;

        Assert.Equal(VoiceJoinCoordinator.VoiceJoinStatus.Joined, result.Status);
        Assert.Equal(sessionId, result.Session?.SessionId);
    }

    private sealed class SendCounter
    {
        public int Count { get; private set; }

        public Task Send(CancellationToken cancellationToken)
        {
            Count++;
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Управляемое время для проверки срока жизни кэша без ожидания 30 секунд.
    /// </summary>
    private sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public void Advance(TimeSpan delta) => _utcNow += delta;

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
