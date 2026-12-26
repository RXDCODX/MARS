using MARS.Twitch.Application.Configuration;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.Connection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Client.Enums;
using TwitchLib.Client.Events;
using TwitchLib.Client.Interfaces;
using TwitchLib.Client.Models;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Монитор живости чата Twitch: активная проверка бота по USERSTATE/NOTICE и
/// пассивный PING-watchdog. Сеть не нужна — события и сырые IRC-строки
/// подаются напрямую, время двигает FakeTimeProvider.
/// </summary>
public class TwitchChatLivenessMonitorTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ProbeMessageHasStableMarkerAndUtcTimestamp()
    {
        var message = TwitchChatLivenessMonitor.BuildProbeMessage(
            new DateTimeOffset(2026, 12, 26, 15, 0, 0, TimeSpan.FromHours(3))
        );

        Assert.Equal("[MARS] probe 2026-12-26T12:00:00Z", message);
    }

    [Fact]
    public void ProbeChannelDefaultsAndInvalidValuesFallBack()
    {
        var configuration = new TwitchConfiguration();

        Assert.Equal("catisaai", configuration.ChatProbeChannel);
        Assert.Equal(TimeSpan.FromMinutes(30), configuration.ChatProbeInterval);
        Assert.Equal(TimeSpan.FromSeconds(30), configuration.ChatProbeTimeout);
        Assert.Equal(TimeSpan.FromMinutes(10), configuration.ChatPingTimeout);

        Assert.Equal("catisaai", TwitchChatLivenessMonitor.ResolveProbeChannel(null));
        Assert.Equal("catisaai", TwitchChatLivenessMonitor.ResolveProbeChannel("  "));
        Assert.Equal("catisaai", TwitchChatLivenessMonitor.ResolveProbeChannel("#"));
        Assert.Equal("catisaai", TwitchChatLivenessMonitor.ResolveProbeChannel(" # "));
        Assert.Equal("other-bot", TwitchChatLivenessMonitor.ResolveProbeChannel(" #Other-Bot "));
        Assert.Equal(
            TimeSpan.FromMinutes(30),
            TwitchChatLivenessMonitor.ResolveProbeInterval(
                new TwitchConfiguration { ChatProbeInterval = TimeSpan.Zero }
            )
        );
        Assert.Equal(
            TimeSpan.FromSeconds(30),
            TwitchChatLivenessMonitor.ResolveProbeTimeout(
                new TwitchConfiguration { ChatProbeTimeout = TimeSpan.FromSeconds(-1) }
            )
        );
        Assert.Equal(
            TimeSpan.FromMinutes(10),
            TwitchChatLivenessMonitor.ResolvePingTimeout(
                new TwitchConfiguration { ChatPingTimeout = TimeSpan.Zero }
            )
        );
    }

    [Fact]
    public async Task InitialJoinUserStateIsNotProbeAckAndSuccessClearsError()
    {
        var context = CreateMonitor(activeAccount: "bot");
        var ct = TestContext.Current.CancellationToken;

        context.Monitor.HandleConnected();
        await context.Monitor.TickAsync(ct);
        context.Client.Verify(
            client => client.JoinChannelAsync(It.IsAny<string>(), It.IsAny<bool>()),
            Times.Never
        );

        // Первый USERSTATE — подтверждение входа в канал; он не считается ответом
        // на проверку, даже если пришёл после начала попытки.
        context.Monitor.ProcessRawLine(":tmi.twitch.tv USERSTATE #catisaai");
        Assert.Null(context.Liveness.Snapshot.LastProbeSucceeded);
        context.Client.Verify(
            client =>
                client.SendMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()),
            Times.Never
        );

        await context.Monitor.TickAsync(ct);
        context.Client.Verify(
            client =>
                client.SendMessageAsync(
                    "catisaai",
                    "[MARS] probe 2026-12-26T12:00:00Z",
                    It.IsAny<bool>()
                ),
            Times.Once
        );
        Assert.Null(context.Liveness.Snapshot.LastProbeSucceeded);

        context.Clock.Advance(TimeSpan.FromSeconds(2));
        context.Monitor.ProcessRawLine(
            "@badge-info=;badges=;color= :tmi.twitch.tv USERSTATE #catisaai"
        );

        var snapshot = context.Liveness.Snapshot;
        Assert.True(snapshot.LastProbeSucceeded);
        Assert.Null(snapshot.LastProbeError);
        Assert.Equal(2000, snapshot.LastProbeLatencyMs);
        Assert.Equal(Start.AddSeconds(2), snapshot.LastProbeAtUtc);
        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );

        // Следующая проверка — через 30 минут; с уже готовым каналом сообщение
        // уходит в том же тике, без ожидания USERSTATE входа.
        AdvanceWithPings(context, TimeSpan.FromMinutes(29).Add(TimeSpan.FromSeconds(59)));
        await context.Monitor.TickAsync(ct);
        context.Client.Verify(
            client =>
                client.SendMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()),
            Times.Once
        );

        context.Clock.Advance(TimeSpan.FromSeconds(1));
        await context.Monitor.TickAsync(ct);
        context.Client.Verify(
            client => client.SendMessageAsync("catisaai", It.IsAny<string>(), It.IsAny<bool>()),
            Times.Exactly(2)
        );
    }

    [Fact]
    public async Task InitialTwoChannelConnectionNeverJoinsOrAcksOnJoinUserState()
    {
        var context = CreateMonitor(activeAccount: "bot", probeChannel: "other-bot");
        var ct = TestContext.Current.CancellationToken;

        context.Monitor.HandleConnected();
        await context.Monitor.TickAsync(ct);

        context.Client.Verify(
            client => client.JoinChannelAsync(It.IsAny<string>(), It.IsAny<bool>()),
            Times.Never
        );

        // Вход в основной канал — это ещё не готовность канала проверки.
        context.Monitor.ProcessRawLine(":tmi.twitch.tv USERSTATE #rxdcodx");
        await context.Monitor.TickAsync(ct);
        context.Client.Verify(
            client =>
                client.SendMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()),
            Times.Never
        );
        Assert.Null(context.Liveness.Snapshot.LastProbeSucceeded);

        // Первый USERSTATE канала проверки — только готовность, не подтверждение.
        context.Monitor.ProcessRawLine(":tmi.twitch.tv USERSTATE #other-bot");
        await context.Monitor.TickAsync(ct);
        context.Client.Verify(
            client =>
                client.SendMessageAsync(
                    "other-bot",
                    "[MARS] probe 2026-12-26T12:00:00Z",
                    It.IsAny<bool>()
                ),
            Times.Once
        );
        Assert.Null(context.Liveness.Snapshot.LastProbeSucceeded);

        context.Monitor.ProcessRawLine(":tmi.twitch.tv USERSTATE #other-bot");
        Assert.True(context.Liveness.Snapshot.LastProbeSucceeded);
        context.Client.Verify(
            client => client.JoinChannelAsync(It.IsAny<string>(), It.IsAny<bool>()),
            Times.Never
        );
    }

    [Fact]
    public async Task ProbeTimeoutRecordsFailureAndForcesRecovery()
    {
        var context = CreateMonitor(activeAccount: "bot");
        var ct = TestContext.Current.CancellationToken;
        await ConnectAndSendProbeAsync(context, ct);

        context.Clock.Advance(TimeSpan.FromSeconds(31));
        await context.Monitor.TickAsync(ct);

        var snapshot = context.Liveness.Snapshot;
        Assert.False(snapshot.LastProbeSucceeded);
        Assert.Equal("timeout", snapshot.LastProbeError);
        Assert.Null(snapshot.LastProbeLatencyMs);
        Assert.Equal(Start.AddSeconds(31), snapshot.LastProbeAtUtc);
        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync("probe-timeout", It.IsAny<CancellationToken>()),
            Times.Once
        );

        await context.Monitor.TickAsync(ct);
        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task ReadinessTimeoutTreatsProbeAsFailedAndForcesRecovery()
    {
        var context = CreateMonitor(activeAccount: "bot");
        var ct = TestContext.Current.CancellationToken;

        context.Monitor.HandleConnected();
        await context.Monitor.TickAsync(ct);
        context.Clock.Advance(TimeSpan.FromSeconds(31));
        await context.Monitor.TickAsync(ct);

        context.Client.Verify(
            client =>
                client.SendMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()),
            Times.Never
        );
        var snapshot = context.Liveness.Snapshot;
        Assert.False(snapshot.LastProbeSucceeded);
        Assert.Equal("timeout", snapshot.LastProbeError);
        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync("probe-timeout", It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task NoticeDuringPendingProbeRecordsFailureWithoutReconnect()
    {
        var context = CreateMonitor(activeAccount: "bot");
        var ct = TestContext.Current.CancellationToken;
        await ConnectAndSendProbeAsync(context, ct);

        context.Clock.Advance(TimeSpan.FromSeconds(5));
        context.Monitor.ProcessRawLine(
            "@msg-id=msg_ratelimit :tmi.twitch.tv NOTICE #catisaai :You are sending messages too fast"
        );

        var snapshot = context.Liveness.Snapshot;
        Assert.False(snapshot.LastProbeSucceeded);
        Assert.Equal("msg_ratelimit: You are sending messages too fast", snapshot.LastProbeError);
        Assert.Equal(Start.AddSeconds(5), snapshot.LastProbeAtUtc);
        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );

        // NOTICE — не повод рвать живое соединение: следующая проверка по расписанию.
        AdvanceWithPings(context, TimeSpan.FromMinutes(29).Add(TimeSpan.FromSeconds(59)));
        await context.Monitor.TickAsync(ct);
        context.Client.Verify(
            client =>
                client.SendMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()),
            Times.Once
        );

        context.Clock.Advance(TimeSpan.FromSeconds(1));
        await context.Monitor.TickAsync(ct);
        context.Client.Verify(
            client => client.SendMessageAsync("catisaai", It.IsAny<string>(), It.IsAny<bool>()),
            Times.Exactly(2)
        );
        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task NoticeDuringReadinessWaitRecordsFailureWithoutReconnect()
    {
        var context = CreateMonitor(activeAccount: "bot");
        var ct = TestContext.Current.CancellationToken;

        context.Monitor.HandleConnected();
        await context.Monitor.TickAsync(ct);

        context.Monitor.ProcessRawLine(
            "@msg-id=msg_channel_suspended :tmi.twitch.tv NOTICE #catisaai :This channel has been suspended"
        );

        var snapshot = context.Liveness.Snapshot;
        Assert.False(snapshot.LastProbeSucceeded);
        Assert.Equal(
            "msg_channel_suspended: This channel has been suspended",
            snapshot.LastProbeError
        );
        Assert.Null(snapshot.LastProbeLatencyMs);
        context.Client.Verify(
            client =>
                client.SendMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()),
            Times.Never
        );
        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );

        await context.Monitor.TickAsync(ct);
        context.Client.Verify(
            client =>
                client.SendMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()),
            Times.Never
        );
    }

    [Fact]
    public async Task FallbackModeSkipsProbeButPingWatchdogForcesRecovery()
    {
        var context = CreateMonitor(activeAccount: "owner", fallback: true);
        var ct = TestContext.Current.CancellationToken;

        context.Monitor.HandleConnected();
        await context.Monitor.TickAsync(ct);
        context.Client.Verify(
            client => client.JoinChannelAsync(It.IsAny<string>(), It.IsAny<bool>()),
            Times.Never
        );
        context.Client.Verify(
            client =>
                client.SendMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()),
            Times.Never
        );

        context.Clock.Advance(TimeSpan.FromMinutes(10));
        await context.Monitor.TickAsync(ct);
        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );

        context.Clock.Advance(TimeSpan.FromSeconds(1));
        await context.Monitor.TickAsync(ct);

        context.Recovery.Verify(
            recovery => recovery.ForceReconnectAsync("ping-timeout", It.IsAny<CancellationToken>()),
            Times.Once
        );
        context.Client.Verify(
            client =>
                client.SendMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()),
            Times.Never
        );
        Assert.Null(context.Liveness.Snapshot.LastProbeAtUtc);
        Assert.Null(context.Liveness.Snapshot.LastPingAtUtc);
    }

    [Fact]
    public async Task IncomingPingResetsWatchdogDeadline()
    {
        var context = CreateMonitor(activeAccount: "owner", fallback: true);
        var ct = TestContext.Current.CancellationToken;

        context.Monitor.HandleConnected();
        context.Clock.Advance(TimeSpan.FromMinutes(9));
        context.Monitor.ProcessRawLine("PING :tmi.twitch.tv");

        Assert.Equal(Start.AddMinutes(9), context.Liveness.Snapshot.LastPingAtUtc);

        context.Clock.Advance(TimeSpan.FromMinutes(9));
        await context.Monitor.TickAsync(ct);
        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );

        context.Clock.Advance(TimeSpan.FromMinutes(1).Add(TimeSpan.FromSeconds(1)));
        await context.Monitor.TickAsync(ct);
        context.Recovery.Verify(
            recovery => recovery.ForceReconnectAsync("ping-timeout", It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public void StalePingWhileDisconnectedIsIgnored()
    {
        var context = CreateMonitor(activeAccount: "owner", fallback: true);

        context.Monitor.ProcessRawLine("PING :tmi.twitch.tv");
        Assert.Null(context.Liveness.Snapshot.LastPingAtUtc);

        context.Monitor.HandleConnected();
        context.Clock.Advance(TimeSpan.FromMinutes(1));
        context.Monitor.ProcessRawLine("PING :tmi.twitch.tv");
        Assert.Equal(Start.AddMinutes(1), context.Liveness.Snapshot.LastPingAtUtc);

        context.Monitor.HandleDisconnected();
        context.Clock.Advance(TimeSpan.FromMinutes(1));
        context.Monitor.ProcessRawLine("PING :tmi.twitch.tv");
        Assert.Equal(Start.AddMinutes(1), context.Liveness.Snapshot.LastPingAtUtc);
    }

    [Fact]
    public async Task LoginStallAfterSocketOpenForcesReconnect()
    {
        var context = CreateMonitor(activeAccount: "bot");
        var ct = TestContext.Current.CancellationToken;

        context.ConnectionState.IsConnected = true;
        await context.Monitor.TickAsync(ct);
        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );

        context.Clock.Advance(TimeSpan.FromSeconds(31));
        await context.Monitor.TickAsync(ct);

        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync("login-timeout", It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task ConnectedEventCancelsLoginTimeoutDeadline()
    {
        var context = CreateMonitor(activeAccount: "bot");
        var ct = TestContext.Current.CancellationToken;

        context.ConnectionState.IsConnected = true;
        await context.Monitor.TickAsync(ct);
        context.Clock.Advance(TimeSpan.FromSeconds(20));

        context.Monitor.HandleConnected();
        context.Clock.Advance(TimeSpan.FromSeconds(15));
        await context.Monitor.TickAsync(ct);

        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task DisconnectResetsLoginTimeoutDeadline()
    {
        var context = CreateMonitor(activeAccount: "bot");
        var ct = TestContext.Current.CancellationToken;

        context.ConnectionState.IsConnected = true;
        await context.Monitor.TickAsync(ct);
        context.Clock.Advance(TimeSpan.FromSeconds(20));
        context.Monitor.HandleDisconnected();

        await context.Monitor.TickAsync(ct);
        context.Clock.Advance(TimeSpan.FromSeconds(20));
        await context.Monitor.TickAsync(ct);
        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );

        context.Clock.Advance(TimeSpan.FromSeconds(11));
        await context.Monitor.TickAsync(ct);
        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync("login-timeout", It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task FailedRecoveryResetsMonitorStateAndAllowsRetry()
    {
        var context = CreateMonitor(activeAccount: "owner", fallback: true);
        context
            .Recovery.Setup(instance =>
                instance.ForceReconnectAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(false);
        var ct = TestContext.Current.CancellationToken;

        context.Monitor.HandleConnected();
        context.Clock.Advance(TimeSpan.FromMinutes(10).Add(TimeSpan.FromSeconds(1)));
        await context.Monitor.TickAsync(ct);

        context.Recovery.Verify(
            recovery => recovery.ForceReconnectAsync("ping-timeout", It.IsAny<CancellationToken>()),
            Times.Once
        );

        // После неудачного восстановления соединение считается потерянным:
        // устаревший PING не обновляет диагностику, а следующий тик не крутит
        // восстановление в цикле.
        context.Monitor.ProcessRawLine("PING :tmi.twitch.tv");
        Assert.Null(context.Liveness.Snapshot.LastPingAtUtc);
        await context.Monitor.TickAsync(ct);
        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Once
        );

        context.ConnectionState.IsConnected = true;
        await context.Monitor.TickAsync(ct);
        context.Clock.Advance(TimeSpan.FromSeconds(31));
        await context.Monitor.TickAsync(ct);
        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync("login-timeout", It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task StopAsyncPreventsTimeoutRecovery()
    {
        var context = CreateMonitor(activeAccount: "bot");
        var ct = TestContext.Current.CancellationToken;

        await context.Monitor.StartAsync(ct);
        try
        {
            context.ConnectionState.IsConnected = true;
            await context.Monitor.TickAsync(ct);
            context.Clock.Advance(TimeSpan.FromSeconds(31));
            await context.Monitor.StopAsync(ct);
            await context.Monitor.TickAsync(ct);
        }
        finally
        {
            context.Monitor.Dispose();
        }

        context.Recovery.Verify(
            recovery =>
                recovery.ForceReconnectAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never
        );
    }

    [Fact]
    public async Task ConfigurableProbeIntervalIsRespected()
    {
        var context = CreateMonitor(
            activeAccount: "bot",
            probeInterval: TimeSpan.FromMinutes(1),
            probeTimeout: TimeSpan.FromSeconds(5)
        );
        var ct = TestContext.Current.CancellationToken;

        context.Monitor.HandleConnected();
        await context.Monitor.TickAsync(ct);
        context.Monitor.ProcessRawLine(":tmi.twitch.tv USERSTATE #catisaai");
        await context.Monitor.TickAsync(ct);
        context.Monitor.ProcessRawLine(":tmi.twitch.tv USERSTATE #catisaai");
        Assert.True(context.Liveness.Snapshot.LastProbeSucceeded);

        context.Clock.Advance(TimeSpan.FromSeconds(59));
        await context.Monitor.TickAsync(ct);
        context.Client.Verify(
            client =>
                client.SendMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()),
            Times.Once
        );

        context.Clock.Advance(TimeSpan.FromSeconds(1));
        await context.Monitor.TickAsync(ct);
        context.Client.Verify(
            client => client.SendMessageAsync("catisaai", It.IsAny<string>(), It.IsAny<bool>()),
            Times.Exactly(2)
        );
    }

    [Fact]
    public async Task RawLinesFlowThroughProxySubscriptionsAcrossClientReplacement()
    {
        var clock = new FakeTimeProvider(Start);
        var proxy = TwitchClientProxy.Create();
        var firstClient = CreateClientMock(["rxdcodx", "catisaai"]);
        var secondClient = CreateClientMock(["rxdcodx", "catisaai"]);
        TwitchClientProxy.GetProxyInstance(proxy).ReplaceClient(firstClient.Object);

        var recovery = new Mock<ITwitchChatRecovery>();
        var connectionState = new TestConnectionState();
        var liveness = new TwitchChatLivenessState();
        var monitor = new TwitchChatLivenessMonitor(
            proxy,
            recovery.Object,
            connectionState,
            new StaticOptionsMonitor<TwitchConfiguration>(new TwitchConfiguration()),
            clock,
            liveness,
            NullLogger<TwitchChatLivenessMonitor>.Instance
        );

        await monitor.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            monitor.HandleConnected();
            firstClient.Raise(
                client => client.OnSendReceiveData += null,
                firstClient.Object,
                new OnSendReceiveDataArgs(SendReceiveDirection.Received, "PING :tmi.twitch.tv")
            );
            Assert.Equal(Start, liveness.Snapshot.LastPingAtUtc);

            TwitchClientProxy.GetProxyInstance(proxy).ReplaceClient(secondClient.Object);
            clock.Advance(TimeSpan.FromSeconds(10));
            secondClient.Raise(
                client => client.OnSendReceiveData += null,
                secondClient.Object,
                new OnSendReceiveDataArgs(SendReceiveDirection.Received, "PING :tmi.twitch.tv")
            );
            Assert.Equal(Start.AddSeconds(10), liveness.Snapshot.LastPingAtUtc);
        }
        finally
        {
            await monitor.StopAsync(CancellationToken.None);
            monitor.Dispose();
        }
    }

    private static void AdvanceWithPings(MonitorContext context, TimeSpan duration)
    {
        var remaining = duration;
        while (remaining > TimeSpan.Zero)
        {
            var step = remaining < TimeSpan.FromMinutes(5) ? remaining : TimeSpan.FromMinutes(5);
            context.Clock.Advance(step);
            remaining -= step;
            context.Monitor.ProcessRawLine("PING :tmi.twitch.tv");
        }
    }

    private static async Task ConnectAndSendProbeAsync(
        MonitorContext context,
        CancellationToken cancellationToken
    )
    {
        context.Monitor.HandleConnected();
        await context.Monitor.TickAsync(cancellationToken);
        context.Monitor.ProcessRawLine(":tmi.twitch.tv USERSTATE #catisaai");
        await context.Monitor.TickAsync(cancellationToken);
        context.Client.Verify(
            client => client.SendMessageAsync("catisaai", It.IsAny<string>(), It.IsAny<bool>()),
            Times.Once
        );
    }

    private static MonitorContext CreateMonitor(
        string activeAccount = "bot",
        bool fallback = false,
        TimeSpan? probeInterval = null,
        TimeSpan? probeTimeout = null,
        TimeSpan? pingTimeout = null,
        string? probeChannel = null
    )
    {
        var clock = new FakeTimeProvider(Start);
        var effectiveProbeChannel = probeChannel ?? "catisaai";
        var client = CreateClientMock(["rxdcodx", effectiveProbeChannel]);
        var recovery = new Mock<ITwitchChatRecovery>();
        recovery
            .Setup(instance =>
                instance.ForceReconnectAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(true);

        var connectionState = new TestConnectionState
        {
            ActiveChatAccount = activeAccount,
            IsChatFallback = fallback,
        };
        var liveness = new TwitchChatLivenessState();
        var configuration = new TwitchConfiguration
        {
            ChatProbeChannel = effectiveProbeChannel,
            ChatProbeInterval = probeInterval ?? TimeSpan.FromMinutes(30),
            ChatProbeTimeout = probeTimeout ?? TimeSpan.FromSeconds(30),
            ChatPingTimeout = pingTimeout ?? TimeSpan.FromMinutes(10),
        };
        var monitor = new TwitchChatLivenessMonitor(
            client.Object,
            recovery.Object,
            connectionState,
            new StaticOptionsMonitor<TwitchConfiguration>(configuration),
            clock,
            liveness,
            NullLogger<TwitchChatLivenessMonitor>.Instance
        );

        return new MonitorContext(monitor, clock, client, recovery, liveness, connectionState);
    }

    private static Mock<ITwitchClient> CreateClientMock(string[] joinedChannels)
    {
        var joined = joinedChannels.Select(channel => JoinedChannelOf(channel)).ToArray();
        var client = new Mock<ITwitchClient>();
        client.SetupGet(instance => instance.JoinedChannels).Returns(joined);
        client
            .Setup(instance => instance.JoinChannelAsync(It.IsAny<string>(), It.IsAny<bool>()))
            .Returns(Task.CompletedTask);
        client
            .Setup(instance =>
                instance.SendMessageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>())
            )
            .Returns(Task.CompletedTask);
        client.Setup(instance => instance.ConnectAsync()).ReturnsAsync(true);
        client.Setup(instance => instance.DisconnectAsync()).Returns(Task.CompletedTask);
        return client;
    }

    private static JoinedChannel JoinedChannelOf(string channel) => new(channel);

    private sealed record MonitorContext(
        TwitchChatLivenessMonitor Monitor,
        FakeTimeProvider Clock,
        Mock<ITwitchClient> Client,
        Mock<ITwitchChatRecovery> Recovery,
        TwitchChatLivenessState Liveness,
        TestConnectionState ConnectionState
    );

    private sealed class FakeTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    private sealed class TestConnectionState : ITwitchConnectionState
    {
        public bool IsConnected { get; set; }

        public string BotName { get; set; } = string.Empty;

        public string JoinedChannels { get; set; } = string.Empty;

        public DateTime? LastConnectedAt { get; set; }

        public DateTime? LastDisconnectedAt { get; set; }

        public string? LastDisconnectReason { get; set; }

        public int ReconnectAttempts { get; set; }

        public bool IsReconnecting { get; set; }

        public string ActiveChatAccount { get; set; } = "owner";

        public bool IsChatFallback { get; set; }
    }
}
