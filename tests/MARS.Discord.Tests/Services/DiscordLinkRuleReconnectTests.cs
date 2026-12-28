using DSharpPlus;
using DSharpPlus.EventArgs;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.LinkRules;
using MARS.Shared.Kernel.Observability;
using MARS.Shared.Kernel.Text;
using Microsoft.Extensions.Logging;
using Moq;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Догон после каждого переподключения, сериализация проходов и причина
/// ожидания подключения (token-missing) без спама и ложного Succeeded.
/// </summary>
public sealed class DiscordLinkRuleReconnectTests
{
    private const ulong GuildId = 1;
    private const ulong ChannelId = 10;
    private const ulong MessageId = 100;
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ReconnectRunsSecondIdempotentBackfillPass()
    {
        var harness = new Harness();
        harness.MessagesByChannel[ChannelId] = [History(MessageId)];
        var ct = TestContext.Current.CancellationToken;

        await harness.Replacer.StartAsync(ct);
        await WaitUntilAsync(() => harness.GetMessagesCalls >= 1);
        await WaitUntilAsync(() => harness.BackfillCompletedLogs == 1);

        Assert.NotNull(harness.ConnectionHandler);
        harness.ConnectionGeneration++;
        await harness.ConnectionHandler!();
        await WaitUntilAsync(() => harness.GetMessagesCalls >= 2);
        await WaitUntilAsync(() => harness.BackfillCompletedLogs == 2);

        harness.Gateway.Verify(
            gateway =>
                gateway.SendReplyAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    MessageId,
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        harness.Gateway.Verify(
            gateway => gateway.RegisterConnectionEstablishedHandler(It.IsAny<Func<Task>>()),
            Times.Once
        );
        await harness.Replacer.StopAsync(ct);
    }

    [Fact]
    public async Task ConnectionEventDuringFirstPassDoesNotTriggerExtraPassForSameGeneration()
    {
        var harness = new Harness { IsConnected = false };
        harness.MessagesByChannel[ChannelId] = [History(MessageId)];
        var firstEntered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        harness
            .Gateway.Setup(gateway =>
                gateway.GetChannelMessagesAsync(ChannelId, 0, 50, It.IsAny<CancellationToken>())
            )
            .Returns(
                async (ulong _, ulong _, int _, CancellationToken _) =>
                {
                    var call = Interlocked.Increment(ref calls);
                    if (call == 1)
                    {
                        firstEntered.TrySetResult();
                        await release.Task;
                    }

                    return (IReadOnlyList<DiscordHistoryMessage>)[History(MessageId)];
                }
            );
        var ct = TestContext.Current.CancellationToken;

        await harness.Replacer.StartAsync(ct);
        harness.ConnectionGeneration = 1;
        harness.IsConnected = true;
        await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);

        // Событие подключения приходит уже после старта первого прохода.
        await harness.ConnectionHandler!();
        release.TrySetResult();
        await WaitUntilAsync(() => harness.BackfillCompletedLogs == 1);
        await Task.Delay(100, ct);

        Assert.Equal(1, Volatile.Read(ref calls));
        Assert.Equal(1, harness.BackfillCompletedLogs);

        harness.ConnectionGeneration = 2;
        await harness.ConnectionHandler!();
        await WaitUntilAsync(() => Volatile.Read(ref calls) == 2);
        await harness.Replacer.StopAsync(ct);
    }

    [Fact]
    public async Task RestartAfterStopRunsBackfillPumpAgain()
    {
        var harness = new Harness();
        harness.MessagesByChannel[ChannelId] = [History(MessageId)];
        var ct = TestContext.Current.CancellationToken;

        await harness.Replacer.StartAsync(ct);
        await WaitUntilAsync(() => harness.BackfillCompletedLogs == 1);
        await harness.Replacer.StopAsync(ct);

        await harness.Replacer.StartAsync(ct);
        await WaitUntilAsync(() => harness.BackfillCompletedLogs == 2);
        await harness.Replacer.StopAsync(ct);
    }

    [Fact]
    public async Task ConcurrentBackfillPassesAreSerialized()
    {
        var harness = new Harness();
        harness.MessagesByChannel[ChannelId] = [History(MessageId)];
        var firstEntered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var active = 0;
        var maxActive = 0;
        harness
            .Gateway.Setup(gateway =>
                gateway.GetChannelMessagesAsync(ChannelId, 0, 50, It.IsAny<CancellationToken>())
            )
            .Returns(
                async (ulong _, ulong _, int _, CancellationToken _) =>
                {
                    var call = Interlocked.Increment(ref calls);
                    var current = Interlocked.Increment(ref active);
                    UpdateMax(ref maxActive, current);
                    try
                    {
                        if (call == 1)
                        {
                            firstEntered.TrySetResult();
                            await release.Task;
                        }

                        return (IReadOnlyList<DiscordHistoryMessage>)[History(MessageId)];
                    }
                    finally
                    {
                        Interlocked.Decrement(ref active);
                    }
                }
            );
        var ct = TestContext.Current.CancellationToken;

        var first = harness.Replacer.BackfillAsync(ct);
        await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        var second = harness.Replacer.BackfillAsync(ct);
        await Task.Delay(50, ct);

        Assert.Equal(1, Volatile.Read(ref calls));
        Assert.False(second.IsCompleted);

        release.TrySetResult();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Equal(1, maxActive);
        Assert.Equal(2, Volatile.Read(ref calls));
    }

    [Fact]
    public async Task WaitForConnectionLogsConcreteReasonOncePerStateChange()
    {
        var harness = new Harness { IsConnected = false };
        harness
            .Gateway.Setup(gateway => gateway.GetGatewayStatus())
            .Returns(() => harness.GatewayStatus);
        harness.GatewayStatus = new DiscordGatewayStatusSnapshot(
            DiscordGatewayConnectionState.Faulted,
            false,
            null,
            Now,
            "token-missing",
            "Токен Discord не задан в конфигурации",
            null,
            null,
            0,
            null
        );
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken
        );

        var run = harness.Replacer.RunBackfillWhenConnectedAsync(cts.Token);
        await WaitUntilAsync(() => harness.WaitingForConnectionLogs >= 1);
        await Task.Delay(40, TestContext.Current.CancellationToken);

        Assert.Equal(1, harness.WaitingForConnectionLogs);
        Assert.Contains(
            harness.Logger.Entries,
            entry =>
                entry.Level == LogLevel.Warning
                && entry.Message.Contains("token-missing", StringComparison.Ordinal)
        );

        harness.GatewayStatus = harness.GatewayStatus with
        {
            LastDisconnectReason = "token-unauthorized",
            LastError = "401 Unauthorized",
        };
        await WaitUntilAsync(() => harness.WaitingForConnectionLogs >= 2);

        Assert.Equal(2, harness.WaitingForConnectionLogs);
        Assert.Contains(
            harness.Logger.Entries,
            entry => entry.Message.Contains("token-unauthorized", StringComparison.Ordinal)
        );
        Assert.Empty(harness.Activity.Invocations);
        Assert.Equal(0, harness.GetMessagesCalls);

        await cts.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    private static void UpdateMax(ref int target, int value)
    {
        while (true)
        {
            var current = Volatile.Read(ref target);
            if (value <= current)
            {
                return;
            }

            if (Interlocked.CompareExchange(ref target, value, current) == current)
            {
                return;
            }
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Условие не наступило за отведённое время.");
            }

            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
    }

    private static DiscordHistoryMessage History(ulong messageId) =>
        new(
            messageId,
            GuildId,
            ChannelId,
            "general",
            1000,
            "pyro",
            "Pyro",
            false,
            null,
            "смотри https://twitter.com/x/status/1",
            DateTimeOffset.UtcNow.AddMinutes(-30),
            false,
            false
        );

    private sealed class Harness
    {
        public Harness()
        {
            var gateway = Gateway;
            gateway.SetupGet(g => g.IsConnected).Returns(() => IsConnected);
            gateway.SetupGet(g => g.ConnectionGeneration).Returns(() => ConnectionGeneration);
            gateway
                .Setup(g => g.GetGatewayStatus())
                .Returns(() =>
                    IsConnected
                        ? new DiscordGatewayStatusSnapshot(
                            DiscordGatewayConnectionState.Connected,
                            true,
                            Now,
                            null,
                            null,
                            null,
                            Now,
                            25,
                            0,
                            null
                        )
                        : GatewayStatus
                );
            gateway
                .Setup(g =>
                    g.RegisterMessageCreatedHandler(
                        It.IsAny<Func<DiscordClient, MessageCreatedEventArgs, Task>>()
                    )
                )
                .Callback<Func<DiscordClient, MessageCreatedEventArgs, Task>>(handler =>
                    MessageHandler = handler
                );
            gateway
                .Setup(g => g.RegisterConnectionEstablishedHandler(It.IsAny<Func<Task>>()))
                .Callback<Func<Task>>(handler => ConnectionHandler = handler);
            gateway
                .Setup(g =>
                    g.GetChannelMessagesAsync(
                        It.IsAny<ulong>(),
                        0,
                        50,
                        It.IsAny<CancellationToken>()
                    )
                )
                .Returns(
                    (ulong channelId, ulong _, int _, CancellationToken _) =>
                    {
                        Interlocked.Increment(ref _getMessagesCalls);
                        return Task.FromResult<IReadOnlyList<DiscordHistoryMessage>>(
                            MessagesByChannel.TryGetValue(channelId, out var messages)
                                ? messages
                                : []
                        );
                    }
                );
            gateway
                .Setup(g =>
                    g.HasOwnReplyAsync(
                        It.IsAny<ulong>(),
                        It.IsAny<ulong>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .ReturnsAsync(false);
            gateway
                .Setup(g =>
                    g.SendReplyAsync(
                        It.IsAny<ulong>(),
                        It.IsAny<string>(),
                        It.IsAny<ulong>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .ReturnsAsync(() => DiscordOperationResult.Ok());
            gateway
                .Setup(g =>
                    g.SendMessageAsync(
                        It.IsAny<ulong>(),
                        It.IsAny<string>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .ReturnsAsync(() => DiscordOperationResult.Ok());
            gateway
                .Setup(g =>
                    g.DeleteMessageAsync(
                        It.IsAny<ulong>(),
                        It.IsAny<ulong>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .ReturnsAsync(() => DiscordOperationResult.Ok());

            var view = new LinkRulesView(
                true,
                [
                    new LinkRuleDefinition(
                        Guid.NewGuid(),
                        0,
                        true,
                        @"https?://(?:www\.)?twitter\.com/(\S+)",
                        "https://fixupx.com/$1",
                        LinkRuleAction.Reply,
                        LinkRulePlatform.Discord,
                        LinkRuleChatScope.Whitelist,
                        false,
                        [new LinkRuleChatRef(LinkRulePlatform.Discord, "10", "general")]
                    ),
                ]
            );
            Replacer = new DiscordLinkRuleReplacer(
                gateway.Object,
                new StubRuleProvider(view),
                TimeProvider.System,
                Activity.Object,
                Logger
            )
            {
                ConnectionPollInterval = TimeSpan.FromMilliseconds(5),
                RulesRetryInitialDelay = TimeSpan.FromMilliseconds(5),
                RulesRetryMaxDelay = TimeSpan.FromMilliseconds(20),
            };
        }

        public Mock<IDiscordGatewayService> Gateway { get; } = new();

        public Mock<IBusinessActivityLogger> Activity { get; } = new();

        public RecordingLogger<DiscordLinkRuleReplacer> Logger { get; } = new();

        public DiscordLinkRuleReplacer Replacer { get; }

        public Dictionary<ulong, IReadOnlyList<DiscordHistoryMessage>> MessagesByChannel { get; } =
        [];

        public bool IsConnected { get; set; } = true;

        public long ConnectionGeneration { get; set; } = 1;

        public DiscordGatewayStatusSnapshot GatewayStatus { get; set; } =
            new(
                DiscordGatewayConnectionState.Disconnected,
                false,
                null,
                null,
                "token-missing",
                "Токен Discord не задан",
                null,
                null,
                0,
                null
            );

        public Func<DiscordClient, MessageCreatedEventArgs, Task>? MessageHandler
        {
            get;
            private set;
        }

        public Func<Task>? ConnectionHandler { get; private set; }

        public int GetMessagesCalls => Volatile.Read(ref _getMessagesCalls);

        public int WaitingForConnectionLogs =>
            Logger.Entries.Count(entry =>
                entry.Message.Contains("ожидает подключения Discord", StringComparison.Ordinal)
            );

        public int BackfillCompletedLogs =>
            Logger.Entries.Count(entry =>
                entry.Message.Contains(
                    "Догон сообщений замены ссылок завершён",
                    StringComparison.Ordinal
                )
            );

        private int _getMessagesCalls;

        private sealed class StubRuleProvider(LinkRulesView view) : ILinkRuleProvider
        {
            public Task<LinkRulesView> GetAsync(CancellationToken cancellationToken = default) =>
                Task.FromResult(view);

            public Task<LinkRulesView?> TryLoadAsync(
                CancellationToken cancellationToken = default
            ) => Task.FromResult<LinkRulesView?>(view);
        }
    }
}
