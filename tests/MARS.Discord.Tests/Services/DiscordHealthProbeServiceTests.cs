using System.Diagnostics;
using Grpc.Core;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Discord.Infrastructure.Services.HealthCheck;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Settings;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Logging;
using Moq;

namespace MARS.Discord.Tests.Services;

public sealed class DiscordHealthProbeServiceTests
{
    private const ulong ChannelId = 1234567890123456789;
    private const ulong BotId = 777;
    private const ulong MessageId = 555;

    [Fact]
    public async Task SuccessfulEchoRecordsLatencyResetsScheduleAndDeletesMessage()
    {
        var harness = new Harness();
        await harness.ReadyAsync(ChannelId);
        harness
            .Rest.Setup(client =>
                client.SendMessageAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (ulong channelId, string content, CancellationToken _) =>
                {
                    harness.Advance(TimeSpan.FromMilliseconds(42));
                    harness.Service.ObserveMessage(channelId, BotId, BotId, MessageId, content);
                    return Task.FromResult(DiscordProbeSendResult.Ok(MessageId));
                }
            );
        harness
            .Rest.Setup(client =>
                client.DeleteMessageAsync(ChannelId, MessageId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(DiscordProbeDeleteResult.Ok());

        var result = await harness.Service.RunManualAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal(42, result.LatencyMs);
        Assert.Null(result.Error);
        var status = result.Status;
        Assert.Equal(DiscordHealthProbeState.Succeeded, status.State);
        Assert.True(status.Configured);
        Assert.Equal(ChannelId, status.ChannelId);
        Assert.Equal(42, status.LastLatencyMs);
        Assert.Equal(0, status.ConsecutiveFailures);
        Assert.Null(status.LastError);
        Assert.Equal(harness.UtcNow + TimeSpan.FromMinutes(10), status.NextRunAtUtc);
        Assert.NotNull(status.LastRunAtUtc);
        Assert.NotNull(status.LastSuccessAtUtc);
        harness.Gateway.Verify(
            gateway => gateway.NotifyHealthProbeSucceeded(harness.ConnectionGeneration),
            Times.Once
        );
        harness.Gateway.Verify(
            gateway => gateway.NotifyHealthProbeFailed(It.IsAny<long>(), It.IsAny<string?>()),
            Times.Never
        );
        harness.Rest.Verify(
            client =>
                client.DeleteMessageAsync(ChannelId, MessageId, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task DeleteFailureIsOnlyWarningAndDoesNotFailProbe()
    {
        var harness = new Harness();
        await harness.ReadyAsync(ChannelId);
        harness.EchoOnSend(MessageId);
        harness
            .Rest.Setup(client =>
                client.DeleteMessageAsync(ChannelId, MessageId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(
                DiscordProbeDeleteResult.Fail(DiscordRestErrorKind.Network, "сеть недоступна")
            );

        var result = await harness.Service.RunManualAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal(DiscordHealthProbeState.Succeeded, harness.Service.GetStatus().State);
        Assert.Contains(
            harness.Logger.Entries,
            entry =>
                entry.Level == LogLevel.Warning
                && entry.Message.Contains("Не удалось удалить", StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task DeleteExceptionIsOnlyWarning()
    {
        var harness = new Harness();
        await harness.ReadyAsync(ChannelId);
        harness.EchoOnSend(MessageId);
        harness
            .Rest.Setup(client =>
                client.DeleteMessageAsync(ChannelId, MessageId, It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new InvalidOperationException("boom secret-token"));

        var result = await harness.Service.RunManualAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.All(
            harness.Logger.Entries,
            entry => Assert.DoesNotContain("secret-token", entry.Message, StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task EchoTimeoutFailsOnceAndTriggersGatewayRecovery()
    {
        var harness = new Harness(TimeProvider.System);
        harness.Service.EchoTimeout = TimeSpan.FromMilliseconds(30);
        await harness.ReadyAsync(ChannelId);
        harness
            .Rest.Setup(client =>
                client.SendMessageAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(DiscordProbeSendResult.Ok(MessageId));
        harness
            .Rest.Setup(client =>
                client.DeleteMessageAsync(ChannelId, MessageId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(DiscordProbeDeleteResult.Ok());

        var result = await harness.Service.RunManualAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Null(result.LatencyMs);
        Assert.Contains("не вернулось", result.Error!, StringComparison.Ordinal);
        var status = harness.Service.GetStatus();
        Assert.Equal(DiscordHealthProbeState.Failed, status.State);
        Assert.Equal(1, status.ConsecutiveFailures);
        Assert.Equal(result.Error, status.LastError);
        harness.Gateway.Verify(
            gateway =>
                gateway.NotifyHealthProbeFailed(
                    harness.ConnectionGeneration,
                    It.Is<string?>(error => error!.Contains("не вернулось"))
                ),
            Times.Once
        );
        harness.Gateway.Verify(
            gateway => gateway.NotifyHealthProbeSucceeded(It.IsAny<long>()),
            Times.Never
        );
        harness.Rest.Verify(
            client =>
                client.DeleteMessageAsync(ChannelId, MessageId, It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task UnauthorizedSendTriggersTokenRecovery()
    {
        var harness = new Harness();
        await harness.ReadyAsync(ChannelId);
        harness.SendFails(DiscordRestErrorKind.Unauthorized, "401 Unauthorized");

        var result = await harness.Service.RunManualAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Equal(DiscordHealthProbeState.Failed, harness.Service.GetStatus().State);
        Assert.Equal(1, harness.Service.GetStatus().ConsecutiveFailures);
        harness.Gateway.Verify(
            gateway =>
                gateway.NotifyHealthProbeUnauthorized(
                    harness.ConnectionGeneration,
                    "401 Unauthorized"
                ),
            Times.Once
        );
        harness.Gateway.Verify(
            gateway => gateway.NotifyHealthProbeFailed(It.IsAny<long>(), It.IsAny<string?>()),
            Times.Never
        );
        harness.Rest.Verify(
            client =>
                client.DeleteMessageAsync(
                    It.IsAny<ulong>(),
                    It.IsAny<ulong>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task ChannelAccessDeniedIsConfigErrorWithoutReconnect()
    {
        var harness = new Harness();
        await harness.ReadyAsync(ChannelId);
        harness.SendFails(DiscordRestErrorKind.ChannelAccessDenied, "Техканал не найден (404)");

        var result = await harness.Service.RunManualAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Equal(DiscordHealthProbeState.ConfigError, harness.Service.GetStatus().State);
        Assert.Contains(
            harness.Logger.Entries,
            entry =>
                entry.Level == LogLevel.Warning
                && entry.Message.Contains("конфигурации", StringComparison.Ordinal)
        );
        harness.Gateway.Verify(
            gateway => gateway.NotifyHealthProbeUnauthorized(It.IsAny<long>(), It.IsAny<string?>()),
            Times.Never
        );
        harness.Gateway.Verify(
            gateway => gateway.NotifyHealthProbeFailed(It.IsAny<long>(), It.IsAny<string?>()),
            Times.Never
        );
    }

    [Theory]
    [InlineData(DiscordRestErrorKind.Network, "сетевая ошибка")]
    [InlineData(DiscordRestErrorKind.ServerError, "500")]
    [InlineData(DiscordRestErrorKind.Unknown, "неизвестная")]
    public async Task NetworkAndServerErrorsDoNotRecreateClient(
        DiscordRestErrorKind kind,
        string message
    )
    {
        var harness = new Harness();
        await harness.ReadyAsync(ChannelId);
        harness.SendFails(kind, message);

        var result = await harness.Service.RunManualAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Equal(DiscordHealthProbeState.Failed, harness.Service.GetStatus().State);
        harness.Gateway.Verify(
            gateway => gateway.NotifyHealthProbeFailed(It.IsAny<long>(), It.IsAny<string?>()),
            Times.Never
        );
        harness.Gateway.Verify(
            gateway => gateway.NotifyHealthProbeUnauthorized(It.IsAny<long>(), It.IsAny<string?>()),
            Times.Never
        );
    }

    [Fact]
    public async Task SendExceptionIsClassifiedAsFailureWithoutRawDetails()
    {
        var harness = new Harness();
        await harness.ReadyAsync(ChannelId);
        harness
            .Rest.Setup(client =>
                client.SendMessageAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ThrowsAsync(new InvalidOperationException("boom secret-token"));

        var result = await harness.Service.RunManualAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Equal(DiscordHealthProbeState.Failed, harness.Service.GetStatus().State);
        Assert.DoesNotContain("secret-token", result.Error!, StringComparison.Ordinal);
        Assert.All(
            harness.Logger.Entries,
            entry => Assert.DoesNotContain("secret-token", entry.Message, StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task ManualRunWithoutChannelFailsClosed()
    {
        var harness = new Harness();

        var result = await harness.Service.RunManualAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Contains("не настроен", result.Error!, StringComparison.Ordinal);
        Assert.Equal(DiscordHealthProbeState.Disabled, result.Status.State);
        harness.Rest.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ManualRunWithoutGatewayConnectionReturnsClearError()
    {
        var harness = new Harness();
        await harness.ReadyAsync(ChannelId, connected: false);

        var result = await harness.Service.RunManualAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Contains("gateway не подключён", result.Error!, StringComparison.Ordinal);
        harness.Rest.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ManualRunsAreSerialized()
    {
        var harness = new Harness();
        await harness.ReadyAsync(ChannelId);
        var firstSendEntered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var releaseFirst = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var sends = 0;
        harness
            .Rest.Setup(client =>
                client.SendMessageAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                async (ulong channelId, string content, CancellationToken _) =>
                {
                    Interlocked.Increment(ref sends);
                    if (sends == 1)
                    {
                        firstSendEntered.TrySetResult();
                        await releaseFirst.Task;
                    }

                    harness.Service.ObserveMessage(
                        channelId,
                        BotId,
                        BotId,
                        MessageId + (ulong)sends,
                        content
                    );
                    return DiscordProbeSendResult.Ok(MessageId + (ulong)sends);
                }
            );
        harness
            .Rest.Setup(client =>
                client.DeleteMessageAsync(
                    ChannelId,
                    It.IsAny<ulong>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(DiscordProbeDeleteResult.Ok());

        var first = harness.Service.RunManualAsync(TestContext.Current.CancellationToken);
        await firstSendEntered.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken
        );
        var second = harness.Service.RunManualAsync(TestContext.Current.CancellationToken);
        await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.Equal(1, Volatile.Read(ref sends));
        Assert.False(second.IsCompleted);

        releaseFirst.TrySetResult();
        var results = await Task.WhenAll(first, second);

        Assert.All(results, result => Assert.True(result.Success));
        Assert.Equal(2, Volatile.Read(ref sends));
    }

    [Fact]
    public async Task SetChannelPersistsBeforeUpdatingMemoryAndFailureKeepsOldChannel()
    {
        var harness = new Harness();
        await harness.ReadyAsync(ChannelId);

        harness
            .SettingsHealth.Setup(api =>
                api.SetDiscordHealthChannelAsync(222, It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "down")));
        var failure = await harness.Service.SetChannelAsync(
            222,
            TestContext.Current.CancellationToken
        );

        Assert.False(failure.Success);
        Assert.Equal(ChannelId, harness.Service.GetStatus().ChannelId);
        Assert.All(
            harness.Logger.Entries,
            entry => Assert.DoesNotContain("down", entry.Message, StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task ClearChannelDisablesProbe()
    {
        var harness = new Harness();
        await harness.ReadyAsync(ChannelId);

        var result = await harness.Service.SetChannelAsync(
            null,
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Success);
        var status = harness.Service.GetStatus();
        Assert.False(status.Configured);
        Assert.Null(status.ChannelId);
        Assert.Equal(DiscordHealthProbeState.Disabled, status.State);
        Assert.Null(status.NextRunAtUtc);
    }

    [Fact]
    public async Task SettingLoadRetriesWithBackoffThenEnablesProbe()
    {
        var harness = new Harness(TimeProvider.System);
        harness.IsConnected = false;
        harness.Service.SettingRetryInitialDelay = TimeSpan.FromMilliseconds(10);
        harness.Service.SettingRetryMaxDelay = TimeSpan.FromMilliseconds(40);
        var attempts = 0;
        harness
            .SettingsHealth.Setup(api =>
                api.GetDiscordHealthChannelAsync(It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(() =>
            {
                attempts++;
                if (attempts < 3)
                {
                    throw new RpcException(new Status(StatusCode.Unavailable, "down"));
                }

                return new DiscordHealthSettingSnapshot(true, ChannelId, DateTimeOffset.UtcNow);
            });

        await harness.Service.StartAsync(TestContext.Current.CancellationToken);

        await WaitUntilAsync(() =>
            harness.Service.GetStatus()
                is { Configured: true, ChannelId: ChannelId, State: DiscordHealthProbeState.Idle }
        );
        Assert.True(attempts >= 3);
        Assert.All(
            harness.Logger.Entries,
            entry => Assert.DoesNotContain("down", entry.Message, StringComparison.Ordinal)
        );
        await harness.Service.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SettingLoadFailureDisablesProbeAndManualRunReportsLoadError()
    {
        var harness = new Harness(TimeProvider.System);
        harness.Service.SettingRetryInitialDelay = TimeSpan.FromSeconds(5);
        harness
            .SettingsHealth.Setup(api =>
                api.GetDiscordHealthChannelAsync(It.IsAny<CancellationToken>())
            )
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "settings down")));

        await harness.Service.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => harness.Service.GetStatus().LastError is not null);

        var status = harness.Service.GetStatus();
        Assert.False(status.Configured);
        Assert.Equal(DiscordHealthProbeState.Disabled, status.State);
        Assert.Contains("загрузить настройку", status.LastError!, StringComparison.Ordinal);

        var manual = await harness.Service.RunManualAsync(TestContext.Current.CancellationToken);
        Assert.False(manual.Success);
        Assert.Contains("загрузить настройку", manual.Error!, StringComparison.Ordinal);
        harness.Rest.VerifyNoOtherCalls();
        await harness.Service.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SchedulerRunsImmediateAfterConnectionThenEveryTenMinutesAndStopsWhenDisabled()
    {
        var harness = new Harness(new ManualTimerTimeProvider());
        harness.IsConnected = false;
        harness.Service.ProbeInterval = TimeSpan.FromMinutes(10);
        harness
            .SettingsHealth.Setup(api =>
                api.GetDiscordHealthChannelAsync(It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new DiscordHealthSettingSnapshot(true, ChannelId, harness.UtcNow));
        var sendCount = 0;
        harness
            .Rest.Setup(client =>
                client.SendMessageAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (ulong channelId, string content, CancellationToken _) =>
                {
                    var id = (ulong)Interlocked.Increment(ref sendCount) + MessageId;
                    harness.Service.ObserveMessage(channelId, BotId, BotId, id, content);
                    return Task.FromResult(DiscordProbeSendResult.Ok(id));
                }
            );
        harness
            .Rest.Setup(client =>
                client.DeleteMessageAsync(
                    ChannelId,
                    It.IsAny<ulong>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(DiscordProbeDeleteResult.Ok());

        await harness.Service.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() =>
            harness.Service.GetStatus() is { Configured: true, State: DiscordHealthProbeState.Idle }
        );
        Assert.Equal(0, Volatile.Read(ref sendCount));

        harness.IsConnected = true;
        await harness.ConnectionHandler!();
        await WaitUntilAsync(() => Volatile.Read(ref sendCount) == 1);
        await WaitUntilAsync(() =>
            harness.Service.GetStatus().State == DiscordHealthProbeState.Succeeded
        );
        var firstNext = harness.Service.GetStatus().NextRunAtUtc!.Value;
        Assert.Equal(harness.UtcNow + TimeSpan.FromMinutes(10), firstNext);

        harness.AdvanceTo(firstNext);
        await WaitUntilAsync(() => Volatile.Read(ref sendCount) == 2);
        await WaitUntilAsync(() =>
            harness.Service.GetStatus().State == DiscordHealthProbeState.Succeeded
        );
        var secondNext = harness.Service.GetStatus().NextRunAtUtc!.Value;
        Assert.True(secondNext > firstNext);

        await harness.Service.SetChannelAsync(null, TestContext.Current.CancellationToken);
        harness.AdvanceTo(secondNext.AddHours(1));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal(2, Volatile.Read(ref sendCount));
        Assert.Equal(DiscordHealthProbeState.Disabled, harness.Service.GetStatus().State);

        await harness.Service.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ReconnectTriggersImmediateProbeEvenWhenNextRunIsInFuture()
    {
        var harness = new Harness(new ManualTimerTimeProvider());
        harness.IsConnected = false;
        harness.Service.ProbeInterval = TimeSpan.FromMinutes(10);
        harness
            .SettingsHealth.Setup(api =>
                api.GetDiscordHealthChannelAsync(It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new DiscordHealthSettingSnapshot(true, ChannelId, harness.UtcNow));
        var sendCount = 0;
        harness
            .Rest.Setup(client =>
                client.SendMessageAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (ulong channelId, string content, CancellationToken _) =>
                {
                    var id = (ulong)Interlocked.Increment(ref sendCount) + MessageId;
                    harness.Service.ObserveMessage(channelId, BotId, BotId, id, content);
                    return Task.FromResult(DiscordProbeSendResult.Ok(id));
                }
            );

        await harness.Service.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => harness.Service.GetStatus().Configured);
        harness.IsConnected = true;
        await harness.ConnectionHandler!();
        await WaitUntilAsync(() => Volatile.Read(ref sendCount) == 1);
        await WaitUntilAsync(() =>
            harness.Service.GetStatus().State == DiscordHealthProbeState.Succeeded
        );

        var scheduled = harness.Service.GetStatus().NextRunAtUtc!.Value;
        Assert.True(scheduled > harness.UtcNow);

        await harness.ConnectionHandler!();
        await WaitUntilAsync(() => Volatile.Read(ref sendCount) == 2);
        await WaitUntilAsync(() =>
            harness.Service.GetStatus().State == DiscordHealthProbeState.Succeeded
        );
        Assert.True(harness.Service.GetStatus().LastSuccessAtUtc is not null);
        await harness.Service.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SettingLoadRetryUsesExponentialBackoff()
    {
        var harness = new Harness(new ManualTimerTimeProvider());
        harness.IsConnected = false;
        harness.Service.SettingRetryInitialDelay = TimeSpan.FromSeconds(2);
        harness.Service.SettingRetryMaxDelay = TimeSpan.FromSeconds(8);
        var attemptTimes = new List<DateTimeOffset>();
        var attempts = 0;
        harness
            .SettingsHealth.Setup(api =>
                api.GetDiscordHealthChannelAsync(It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(() =>
            {
                attempts++;
                attemptTimes.Add(harness.UtcNow);
                if (attempts < 3)
                {
                    throw new InvalidOperationException("settings unavailable");
                }

                return new DiscordHealthSettingSnapshot(true, ChannelId, harness.UtcNow);
            });

        await harness.Service.StartAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() => attempts >= 1 && harness.ActiveTimerCount > 0);
        harness.AdvanceTo(harness.UtcNow.AddSeconds(2));
        await WaitUntilAsync(() => attempts >= 2 && harness.ActiveTimerCount > 0);
        harness.AdvanceTo(harness.UtcNow.AddSeconds(4));
        await WaitUntilAsync(() => attempts >= 3 && harness.Service.GetStatus().Configured);

        Assert.Equal(TimeSpan.FromSeconds(2), attemptTimes[1] - attemptTimes[0]);
        Assert.Equal(TimeSpan.FromSeconds(4), attemptTimes[2] - attemptTimes[1]);
        await harness.Service.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ObserveMessageIgnoresForeignAuthorChannelAndNonce()
    {
        var harness = new Harness();
        harness
            .SettingsHealth.Setup(api =>
                api.GetDiscordHealthChannelAsync(It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new DiscordHealthSettingSnapshot(true, ChannelId, harness.UtcNow));
        await harness.ReadyAsync(ChannelId);
        harness.IsConnected = false;
        await harness.Service.StartAsync(TestContext.Current.CancellationToken);
        harness.IsConnected = true;
        var sendEntered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        string? sentContent = null;
        harness
            .Rest.Setup(client =>
                client.SendMessageAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                async (ulong channelId, string content, CancellationToken _) =>
                {
                    sentContent = content;
                    sendEntered.TrySetResult();
                    await release.Task;
                    harness.Service.ObserveMessage(channelId, BotId, BotId, MessageId, content);
                    return DiscordProbeSendResult.Ok(MessageId);
                }
            );

        var run = harness.Service.RunManualAsync(TestContext.Current.CancellationToken);
        await sendEntered.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken
        );
        Assert.NotNull(sentContent);

        Assert.False(harness.Service.ObserveMessage(ChannelId, 1, BotId, 1, sentContent));
        Assert.False(harness.Service.ObserveMessage(ChannelId + 1, BotId, BotId, 1, sentContent));
        Assert.False(harness.Service.ObserveMessage(ChannelId, BotId, BotId, 1, "other text"));
        release.TrySetResult();

        var result = await run;
        Assert.True(result.Success);
        Assert.NotNull(harness.MessageHandler);
        await harness.MessageHandler!(null!, null!);
        Assert.True(result.Status.State == DiscordHealthProbeState.Succeeded);
        await harness.Service.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ManualRunReturnsByDeadlineAndRestoresFailedState()
    {
        var harness = new Harness(TimeProvider.System);
        harness.Service.EchoTimeout = TimeSpan.FromSeconds(10);
        harness.Service.ManualRunTimeout = TimeSpan.FromMilliseconds(100);
        await harness.ReadyAsync(ChannelId);
        harness
            .Rest.Setup(client =>
                client.SendMessageAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(DiscordProbeSendResult.Ok(MessageId));
        var stopwatch = Stopwatch.StartNew();

        var result = await harness
            .Service.RunManualAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        stopwatch.Stop();

        Assert.False(result.Success);
        Assert.Contains("не завершилась", result.Error!, StringComparison.Ordinal);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(3));
        var status = harness.Service.GetStatus();
        Assert.Equal(DiscordHealthProbeState.Failed, status.State);
        Assert.Equal(result.Error, status.LastError);
        Assert.Equal(1, status.ConsecutiveFailures);
        Assert.NotNull(status.NextRunAtUtc);
        harness.Gateway.Verify(
            gateway => gateway.NotifyHealthProbeFailed(It.IsAny<long>(), It.IsAny<string?>()),
            Times.Never
        );
    }

    [Fact]
    public async Task ManualCancellationRestoresStateFromChecking()
    {
        var harness = new Harness(TimeProvider.System);
        harness.Service.EchoTimeout = TimeSpan.FromSeconds(10);
        await harness.ReadyAsync(ChannelId);
        var sendStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        harness
            .Rest.Setup(client =>
                client.SendMessageAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                async (ulong _, string _, CancellationToken token) =>
                {
                    sendStarted.TrySetResult();
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                    return DiscordProbeSendResult.Ok(MessageId);
                }
            );
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken
        );

        var run = harness.Service.RunManualAsync(cts.Token);
        await sendStarted.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken
        );
        Assert.Equal(DiscordHealthProbeState.Checking, harness.Service.GetStatus().State);

        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);

        var status = harness.Service.GetStatus();
        Assert.Equal(DiscordHealthProbeState.Idle, status.State);
        Assert.Contains("отменена", status.LastError!, StringComparison.Ordinal);
        harness.Gateway.Verify(
            gateway => gateway.NotifyHealthProbeFailed(It.IsAny<long>(), It.IsAny<string?>()),
            Times.Never
        );
    }

    [Fact]
    public async Task ManualRunWaitingForGateRespectsDeadline()
    {
        var harness = new Harness(TimeProvider.System);
        harness.Service.EchoTimeout = TimeSpan.FromSeconds(10);
        harness.Service.ManualRunTimeout = TimeSpan.FromSeconds(2);
        await harness.ReadyAsync(ChannelId);
        var firstSendEntered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var releaseFirst = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var sends = 0;
        harness
            .Rest.Setup(client =>
                client.SendMessageAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                async (ulong channelId, string content, CancellationToken token) =>
                {
                    var call = Interlocked.Increment(ref sends);
                    if (call == 1)
                    {
                        firstSendEntered.TrySetResult();
                        await releaseFirst.Task.WaitAsync(token);
                    }

                    harness.Service.ObserveMessage(
                        channelId,
                        BotId,
                        BotId,
                        MessageId + (ulong)call,
                        content
                    );
                    return DiscordProbeSendResult.Ok(MessageId + (ulong)call);
                }
            );
        harness
            .Rest.Setup(client =>
                client.DeleteMessageAsync(
                    ChannelId,
                    It.IsAny<ulong>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(DiscordProbeDeleteResult.Ok());

        var first = harness.Service.RunManualAsync(TestContext.Current.CancellationToken);
        await firstSendEntered.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken
        );
        harness.Service.ManualRunTimeout = TimeSpan.FromMilliseconds(100);
        var stopwatch = Stopwatch.StartNew();

        var second = await harness
            .Service.RunManualAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        stopwatch.Stop();

        Assert.False(second.Success);
        Assert.Contains("не завершилась", second.Error!, StringComparison.Ordinal);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(3));
        Assert.Equal(1, Volatile.Read(ref sends));
        Assert.Equal(DiscordHealthProbeState.Checking, harness.Service.GetStatus().State);

        releaseFirst.TrySetResult();
        var firstResult = await first.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken
        );
        Assert.True(firstResult.Success);
        Assert.Equal(DiscordHealthProbeState.Succeeded, harness.Service.GetStatus().State);
    }

    [Fact]
    public async Task ManualSuccessDeleteIsBoundedByDeadline()
    {
        var harness = new Harness(TimeProvider.System);
        harness.Service.ManualRunTimeout = TimeSpan.FromMilliseconds(150);
        await harness.ReadyAsync(ChannelId);
        harness.EchoOnSend(MessageId);
        harness
            .Rest.Setup(client =>
                client.DeleteMessageAsync(ChannelId, MessageId, It.IsAny<CancellationToken>())
            )
            .Returns(
                async (ulong _, ulong _, CancellationToken token) =>
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                    return DiscordProbeDeleteResult.Ok();
                }
            );
        var stopwatch = Stopwatch.StartNew();

        var result = await harness
            .Service.RunManualAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        stopwatch.Stop();

        Assert.True(result.Success);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(3));
        Assert.Equal(DiscordHealthProbeState.Succeeded, harness.Service.GetStatus().State);
    }

    [Fact]
    public async Task EchoWithDifferentMessageIdIsIgnoredWhenRestIdIsKnown()
    {
        var harness = new Harness(TimeProvider.System);
        harness.Service.EchoTimeout = TimeSpan.FromMilliseconds(150);
        await harness.ReadyAsync(ChannelId);
        string? sentContent = null;
        harness
            .Rest.Setup(client =>
                client.SendMessageAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (ulong _, string content, CancellationToken _) =>
                {
                    sentContent = content;
                    return Task.FromResult(DiscordProbeSendResult.Ok(MessageId));
                }
            );
        harness
            .Rest.Setup(client =>
                client.DeleteMessageAsync(ChannelId, MessageId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(DiscordProbeDeleteResult.Ok());

        var run = harness.Service.RunManualAsync(TestContext.Current.CancellationToken);
        await Task.Delay(30, TestContext.Current.CancellationToken);
        Assert.NotNull(sentContent);
        Assert.Equal(DiscordHealthProbeState.Checking, harness.Service.GetStatus().State);

        Assert.False(
            harness.Service.ObserveMessage(ChannelId, BotId, BotId, MessageId + 1, sentContent)
        );
        Assert.True(
            harness.Service.ObserveMessage(ChannelId, BotId, BotId, MessageId, sentContent)
        );

        var result = await run;
        Assert.True(result.Success);
    }

    [Fact]
    public async Task ProbePassesGenerationCapturedAtStartToGateway()
    {
        var harness = new Harness();
        harness.ConnectionGeneration = 7;
        await harness.ReadyAsync(ChannelId);
        harness
            .Rest.Setup(client =>
                client.SendMessageAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (ulong channelId, string content, CancellationToken _) =>
                {
                    harness.ConnectionGeneration = 8;
                    harness.Service.ObserveMessage(channelId, BotId, BotId, MessageId, content);
                    return Task.FromResult(DiscordProbeSendResult.Ok(MessageId));
                }
            );
        harness
            .Rest.Setup(client =>
                client.DeleteMessageAsync(ChannelId, MessageId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(DiscordProbeDeleteResult.Ok());

        var result = await harness.Service.RunManualAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        harness.Gateway.Verify(gateway => gateway.NotifyHealthProbeSucceeded(7), Times.Once);
        harness.Gateway.Verify(gateway => gateway.NotifyHealthProbeSucceeded(8), Times.Never);
    }

    [Fact]
    public async Task ChannelChangeDuringProbeDoesNotApplyOldFailureToNewChannel()
    {
        var harness = new Harness(TimeProvider.System);
        harness.Service.EchoTimeout = TimeSpan.FromMilliseconds(120);
        await harness.ReadyAsync(ChannelId);
        var sendReturned = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        harness
            .Rest.Setup(client =>
                client.SendMessageAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(() =>
            {
                sendReturned.TrySetResult();
                return Task.FromResult(DiscordProbeSendResult.Ok(MessageId));
            });
        harness
            .Rest.Setup(client =>
                client.DeleteMessageAsync(
                    It.IsAny<ulong>(),
                    It.IsAny<ulong>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(DiscordProbeDeleteResult.Ok());

        var oldProbe = harness.Service.RunManualAsync(TestContext.Current.CancellationToken);
        await sendReturned.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken
        );
        await WaitUntilAsync(() =>
            harness.Service.GetStatus().State == DiscordHealthProbeState.Checking
        );

        const ulong newChannelId = ChannelId + 1;
        var setResult = await harness.Service.SetChannelAsync(
            newChannelId,
            TestContext.Current.CancellationToken
        );
        Assert.True(setResult.Success);
        var afterSet = harness.Service.GetStatus();
        Assert.Equal(newChannelId, afterSet.ChannelId);
        Assert.Equal(DiscordHealthProbeState.Idle, afterSet.State);
        Assert.NotNull(afterSet.NextRunAtUtc);

        var oldResult = await oldProbe;
        Assert.False(oldResult.Success);
        var status = harness.Service.GetStatus();
        Assert.Equal(newChannelId, status.ChannelId);
        Assert.Equal(DiscordHealthProbeState.Idle, status.State);
        Assert.Null(status.LastError);
        Assert.Equal(afterSet.NextRunAtUtc, status.NextRunAtUtc);
        harness.Gateway.Verify(
            gateway => gateway.NotifyHealthProbeFailed(It.IsAny<long>(), It.IsAny<string?>()),
            Times.Never
        );
        harness.Gateway.Verify(
            gateway => gateway.NotifyHealthProbeSucceeded(It.IsAny<long>()),
            Times.Never
        );
    }

    [Fact]
    public async Task ChannelChangeDuringProbeDoesNotApplyOldSuccessToNewChannel()
    {
        var harness = new Harness(TimeProvider.System);
        harness.Service.EchoTimeout = TimeSpan.FromSeconds(10);
        await harness.ReadyAsync(ChannelId);
        string? sentContent = null;
        harness
            .Rest.Setup(client =>
                client.SendMessageAsync(
                    ChannelId,
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(
                (ulong _, string content, CancellationToken _) =>
                {
                    sentContent = content;
                    return Task.FromResult(DiscordProbeSendResult.Ok(MessageId));
                }
            );
        harness
            .Rest.Setup(client =>
                client.DeleteMessageAsync(ChannelId, MessageId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(DiscordProbeDeleteResult.Ok());

        var oldProbe = harness.Service.RunManualAsync(TestContext.Current.CancellationToken);
        await WaitUntilAsync(() =>
            sentContent is not null
            && harness.Service.GetStatus().State == DiscordHealthProbeState.Checking
        );

        const ulong newChannelId = ChannelId + 1;
        var setResult = await harness.Service.SetChannelAsync(
            newChannelId,
            TestContext.Current.CancellationToken
        );
        Assert.True(setResult.Success);
        var afterSet = harness.Service.GetStatus();
        Assert.NotNull(sentContent);

        Assert.True(
            harness.Service.ObserveMessage(ChannelId, BotId, BotId, MessageId, sentContent)
        );
        var oldResult = await oldProbe;

        Assert.False(oldResult.Success);
        Assert.Contains("изменилась", oldResult.Error!, StringComparison.Ordinal);
        var status = harness.Service.GetStatus();
        Assert.Equal(newChannelId, status.ChannelId);
        Assert.Equal(DiscordHealthProbeState.Idle, status.State);
        Assert.Null(status.LastSuccessAtUtc);
        Assert.Equal(afterSet.NextRunAtUtc, status.NextRunAtUtc);
        harness.Gateway.Verify(
            gateway => gateway.NotifyHealthProbeSucceeded(It.IsAny<long>()),
            Times.Never
        );
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Условие не наступило за отведённое время.");
            }

            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
    }

    private sealed class Harness
    {
        public Harness(TimeProvider? timeProvider = null)
        {
            Provider = timeProvider ?? new ManualTimeProvider();
            Gateway.SetupGet(gateway => gateway.IsConnected).Returns(() => IsConnected);
            Gateway
                .SetupGet(gateway => gateway.ConnectionGeneration)
                .Returns(() => ConnectionGeneration);
            Gateway
                .Setup(gateway =>
                    gateway.RegisterMessageCreatedHandler(
                        It.IsAny<
                            Func<
                                DSharpPlus.DiscordClient,
                                DSharpPlus.EventArgs.MessageCreatedEventArgs,
                                Task
                            >
                        >()
                    )
                )
                .Callback<
                    Func<
                        DSharpPlus.DiscordClient,
                        DSharpPlus.EventArgs.MessageCreatedEventArgs,
                        Task
                    >
                >(handler => MessageHandler = handler);
            Gateway
                .Setup(gateway =>
                    gateway.RegisterConnectionEstablishedHandler(It.IsAny<Func<Task>>())
                )
                .Callback<Func<Task>>(handler => ConnectionHandler = handler);
            Grpc.SetupGet(client => client.SettingsHealth).Returns(SettingsHealth.Object);
            SettingsHealth
                .Setup(api => api.GetDiscordHealthChannelAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(new DiscordHealthSettingSnapshot(false, null, null));
            SettingsHealth
                .Setup(api =>
                    api.SetDiscordHealthChannelAsync(
                        It.IsAny<ulong?>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .Returns(
                    (ulong? channelId, CancellationToken _) =>
                        Task.FromResult(
                            new DiscordHealthSettingSnapshot(
                                channelId.HasValue,
                                channelId,
                                Provider.GetUtcNow()
                            )
                        )
                );
            Service = new DiscordHealthProbeService(
                Gateway.Object,
                Rest.Object,
                Grpc.Object,
                Provider,
                Activity.Object,
                Logger
            );
        }

        public TimeProvider Provider { get; }

        public DateTimeOffset UtcNow => Provider.GetUtcNow();

        public int ActiveTimerCount =>
            Provider is ManualTimerTimeProvider timer ? timer.TimerCount : 0;

        public void Advance(TimeSpan delta)
        {
            if (Provider is ManualTimerTimeProvider timer)
            {
                timer.AdvanceTo(timer.GetUtcNow() + delta);
            }
            else if (Provider is ManualTimeProvider manual)
            {
                manual.UtcNow += delta;
            }
            else
            {
                throw new InvalidOperationException("Тестовые часы не поддерживают сдвиг.");
            }
        }

        public void AdvanceTo(DateTimeOffset target)
        {
            if (Provider is ManualTimerTimeProvider timer)
            {
                timer.AdvanceTo(target);
            }
            else if (Provider is ManualTimeProvider manual)
            {
                manual.UtcNow = target;
            }
            else
            {
                throw new InvalidOperationException("Тестовые часы не поддерживают сдвиг.");
            }
        }

        public Mock<IDiscordGatewayService> Gateway { get; } = new();

        public Mock<IDiscordProbeRestClient> Rest { get; } = new();

        public Mock<IMarsGrpcClient> Grpc { get; } = new();

        public Mock<ISettingsHealthApi> SettingsHealth { get; } = new();

        public Mock<IBusinessActivityLogger> Activity { get; } = new();

        public RecordingLogger<DiscordHealthProbeService> Logger { get; } = new();

        public DiscordHealthProbeService Service { get; }

        public Func<
            DSharpPlus.DiscordClient,
            DSharpPlus.EventArgs.MessageCreatedEventArgs,
            Task
        >? MessageHandler { get; private set; }

        public Func<Task>? ConnectionHandler { get; private set; }

        public bool IsConnected { get; set; } = true;

        public long ConnectionGeneration { get; set; } = 1;

        public async Task ReadyAsync(ulong channelId, bool connected = true)
        {
            IsConnected = connected;
            var result = await Service.SetChannelAsync(
                channelId,
                TestContext.Current.CancellationToken
            );
            Assert.True(result.Success);
        }

        public void SendFails(DiscordRestErrorKind kind, string error)
        {
            Rest.Setup(client =>
                    client.SendMessageAsync(
                        ChannelId,
                        It.IsAny<string>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .ReturnsAsync(DiscordProbeSendResult.Fail(kind, error));
        }

        public void EchoOnSend(ulong messageId)
        {
            Rest.Setup(client =>
                    client.SendMessageAsync(
                        ChannelId,
                        It.IsAny<string>(),
                        It.IsAny<CancellationToken>()
                    )
                )
                .Returns(
                    (ulong channelId, string content, CancellationToken _) =>
                    {
                        Service.ObserveMessage(channelId, BotId, BotId, messageId, content);
                        return Task.FromResult(DiscordProbeSendResult.Ok(messageId));
                    }
                );
        }
    }
}
