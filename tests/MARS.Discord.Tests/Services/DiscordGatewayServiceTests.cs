using System.Net;
using System.Reflection;
using DSharpPlus;
using DSharpPlus.EventArgs;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using MARS.Discord.Host;
using MARS.Discord.Infrastructure.Services.Gateway;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using DiscordConfig = MARS.Discord.Application.Configuration.DiscordConfiguration;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Подключение к Discord и рассылка событий зарегистрированным обработчикам.
///
/// Подключение к самому Discord не проверяется: оно уходит в сеть, и тест
/// проходил бы или падал в зависимости от доступности внешнего API. Проверяется
/// то, что от него не зависит: отказ без токена, безопасная остановка без
/// подключения и главное — один упавший обработчик не роняет остальные, иначе
/// сломанная фича глушила бы все события бота.
/// </summary>
public class DiscordGatewayServiceTests
{
    private readonly List<string> _calls = [];
    private readonly Mock<IBusinessActivityLogger> _activities = new();
    private readonly DiscordGatewayService _service;

    public DiscordGatewayServiceTests() => _service = Create(string.Empty, _activities.Object);

    [Fact]
    public async Task InvalidVoiceJoinIsLoggedAsRejected()
    {
        var result = await _service.JoinVoiceChannelAsync(
            0,
            10,
            TestContext.Current.CancellationToken
        );

        Assert.Null(result);
        _activities.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "discord-voice"
                        && entry.Action == "join-failed"
                        && entry.Outcome == BusinessActivityOutcome.Rejected
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task MissingTokenDisablesIntegration()
    {
        await _service.StartAsync(TestContext.Current.CancellationToken);

        Assert.False(_service.IsConnected);
        Assert.Null(_service.Client);

        var status = _service.GetGatewayStatus();
        Assert.Equal(DiscordGatewayConnectionState.Faulted, status.State);
        Assert.Equal("token-missing", status.LastDisconnectReason);
        Assert.NotNull(status.LastError);
        _activities.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "discord-bot"
                        && entry.Action == "token-invalid"
                        && entry.Outcome == BusinessActivityOutcome.Failed
                    )
                ),
            Times.Once
        );
        Assert.Null(await _service.EnsureConnectedAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StopWithoutConnectionIsSafe()
    {
        await _service.StopAsync(TestContext.Current.CancellationToken);

        Assert.False(_service.IsConnected);
    }

    /// <summary>
    /// Новые запросы голосового состояния не должны падать без клиента: сервис
    /// живёт и до подключения, а выход из канала вызывается из обработчиков.
    /// </summary>
    [Fact]
    public async Task VoiceStateQueriesAreSafeWithoutClient()
    {
        Assert.Null(_service.GetUserVoiceChannelId(42));
        Assert.Null(_service.GetGuildIdWithChannel(99));

        await _service.SendVoiceLeaveAsync(1, TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Без канала или текста сообщение не отправляется: в Discord есть канал 0
    /// (системный), и отправка туда ушла бы в пустоту.
    /// </summary>
    [Theory]
    [InlineData(0UL, "текст")]
    [InlineData(123UL, "")]
    public async Task InvalidParametersAreRejected(ulong channelId, string message)
    {
        var result = await _service.SendMessageAsync(
            channelId,
            message,
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
    }

    /// <summary>
    /// Статус, API и фоновое подключение должны обслуживать один экземпляр:
    /// две регистрации создавали второй, никогда не подключённый клиент, и
    /// эндпоинт каналов отвечал пустым списком при работающем боте.
    /// </summary>
    [Fact]
    public void GatewayInterfacesResolveToSingleInstance()
    {
        var services = new ServiceCollection();
        services.AddOptions();
        services.AddLogging();
        services.AddSingleton(Mock.Of<IBusinessActivityLogger>());
        services.AddDiscordGateway();

        using var provider = services.BuildServiceProvider();
        var gateway = provider.GetRequiredService<DiscordGatewayService>();

        Assert.Same(gateway, provider.GetRequiredService<IDiscordGatewayService>());
        Assert.Same(gateway, provider.GetRequiredService<IDiscordGatewayStatus>());
        Assert.Same(
            gateway,
            provider
                .GetServices<IHostedService>()
                .Single(service => service is DiscordGatewayService)
        );
    }

    /// <summary>
    /// Без подключения список каналов пуст, а не падает: эндпоинт вызывается
    /// и до старта бота.
    /// </summary>
    [Fact]
    public async Task GuildChannelsAreEmptyWithoutClient()
    {
        Assert.Empty(
            await _service.ListGuildTextChannelsAsync(TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task MessageHandlersAreInvoked()
    {
        _service.RegisterMessageCreatedHandler(
            (_, _) =>
            {
                _calls.Add("message");
                return Task.CompletedTask;
            }
        );

        await InvokeAsync("HandleMessageCreatedAsync");

        Assert.Equal(["message"], _calls);
    }

    [Fact]
    public async Task VoiceStateHandlersAreInvoked()
    {
        _service.RegisterVoiceStateUpdatedHandler(
            (_, _) =>
            {
                _calls.Add("voice");
                return Task.CompletedTask;
            }
        );

        await InvokeAsync("HandleVoiceStateUpdatedAsync");

        Assert.Equal(["voice"], _calls);
    }

    [Fact]
    public async Task InteractionHandlersAreInvoked()
    {
        _service.RegisterInteractionCreatedHandler(
            (_, _) =>
            {
                _calls.Add("interaction");
                return Task.CompletedTask;
            }
        );

        await InvokeAsync("HandleInteractionCreatedAsync");

        Assert.Equal(["interaction"], _calls);
    }

    [Fact]
    public async Task ComponentInteractionHandlersAreInvoked()
    {
        _service.RegisterComponentInteractionCreatedHandler(
            (_, _) =>
            {
                _calls.Add("component");
                return Task.CompletedTask;
            }
        );

        await InvokeAsync("HandleComponentInteractionCreatedAsync");

        Assert.Equal(["component"], _calls);
    }

    /// <summary>
    /// Упавший обработчик не должен глушить следующий: иначе одна сломанная
    /// команда отключала бы все остальные команды бота.
    /// </summary>
    [Fact]
    public async Task FailingHandlerDoesNotStopOthers()
    {
        _service.RegisterMessageCreatedHandler(
            (_, _) => throw new InvalidOperationException("сломано")
        );
        _service.RegisterMessageCreatedHandler(
            (_, _) =>
            {
                _calls.Add("второй");
                return Task.CompletedTask;
            }
        );

        await InvokeAsync("HandleMessageCreatedAsync");

        Assert.Equal(["второй"], _calls);
    }

    [Fact]
    public async Task EventWithoutHandlersDoesNotThrow()
    {
        await InvokeAsync("HandleMessageCreatedAsync");
        await InvokeAsync("HandleVoiceStateUpdatedAsync");
        await InvokeAsync("HandleInteractionCreatedAsync");
        await InvokeAsync("HandleComponentInteractionCreatedAsync");
    }

    /// <summary>
    /// Обработчики рассылаются копией списка: добавление нового во время рассылки
    /// не должно ломать перебор уже зарегистрированных.
    /// </summary>
    [Fact]
    public async Task HandlerRegisteredDuringDispatchDoesNotBreakTheLoop()
    {
        _service.RegisterMessageCreatedHandler(
            (_, _) =>
            {
                _calls.Add("первый");
                _service.RegisterMessageCreatedHandler(
                    (_, _) =>
                    {
                        _calls.Add("добавленный");
                        return Task.CompletedTask;
                    }
                );

                return Task.CompletedTask;
            }
        );

        await InvokeAsync("HandleMessageCreatedAsync");

        Assert.Equal(["первый"], _calls);
    }

    /// <summary>
    /// «Бот уже ответил» определяется ссылкой на сообщение от самого бота:
    /// именно так ответ приходит из истории Discord.
    /// </summary>
    [Fact]
    public void OwnReplyIsDetectedByReference()
    {
        Assert.True(DiscordGatewayService.IsOwnReply([History(2, reference: 1)], 1));
    }

    /// <summary>
    /// Одинаковый текст без ссылки на исходное сообщение ответом не считается:
    /// ту же ссылку в канале публикуют и заново, не отвечая на старое.
    /// </summary>
    [Fact]
    public void SameTextWithoutReferenceIsNotOwnReply()
    {
        Assert.False(DiscordGatewayService.IsOwnReply([History(2, reference: null)], 1));
    }

    /// <summary>
    /// Ответ того же бота на другое сообщение и ответ другого участника
    /// (пусть и бота) не закрывают догон исходного сообщения.
    /// </summary>
    [Fact]
    public void ReplyToAnotherMessageOrFromAnotherAuthorIsNotOwnReply()
    {
        Assert.False(DiscordGatewayService.IsOwnReply([History(2, reference: 3)], 1));
        Assert.False(DiscordGatewayService.IsOwnReply([History(2, reference: 1, own: false)], 1));
    }

    [Fact]
    public async Task ImmediateStopAfterStartIsSafeAndStopsSupervisor()
    {
        var connectGate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var (service, factory) = CreateWithFake(UseFastOptions);
        factory.CreateClient = () =>
            new FakeDiscordGatewayClient { ConnectHandler = _ => connectGate.Task };

        await service.StartAsync(TestContext.Current.CancellationToken);
        await service.StopAsync(TestContext.Current.CancellationToken);
        connectGate.TrySetCanceled(TestContext.Current.CancellationToken);

        Assert.False(service.IsSupervisorRunning);
        Assert.False(service.IsConnected);
        Assert.All(factory.Created, client => Assert.True(client.Disposed));
        Assert.True(factory.Created.Count <= 1);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.True(factory.Created.Count <= 1);
    }

    [Fact]
    public async Task RepeatedStartAndStopKeepsSingleSupervisor()
    {
        var (service, factory) = CreateWithFake(UseFastOptions);
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        await service.StartAsync(ct);
        await Task.Delay(50, ct);

        Assert.Single(factory.Created);
        var first = factory.Created[0];

        await service.StopAsync(ct);
        Assert.False(service.IsSupervisorRunning);
        Assert.True(first.Disposed);
        await service.StopAsync(ct);

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        Assert.Equal(2, factory.Created.Count);
        await service.StopAsync(ct);
        Assert.False(service.IsSupervisorRunning);
    }

    [Fact]
    public async Task EnsureConnectedDuringStopDoesNotStartSecondSupervisor()
    {
        var connectGate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var disconnectGate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var (service, factory) = CreateWithFake(UseFastOptions);
        factory.CreateClient = () =>
            new FakeDiscordGatewayClient
            {
                ConnectHandler = _ => connectGate.Task,
                DisconnectHandler = _ => disconnectGate.Task,
            };
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => factory.Created.Count == 1);

        var stopTask = service.StopAsync(ct);
        var result = await service.EnsureConnectedAsync(ct);
        disconnectGate.TrySetResult();
        connectGate.TrySetCanceled(ct);
        await stopTask;

        Assert.Null(result);
        Assert.Single(factory.Created);
        Assert.False(service.IsSupervisorRunning);
    }

    [Fact]
    public async Task EnsureConnectedReturnsConnectedClient()
    {
        var (service, factory) = CreateWithFake(UseFastOptions);
        var ct = TestContext.Current.CancellationToken;

        var client = await service.EnsureConnectedClientAsync(ct);

        Assert.NotNull(client);
        Assert.Same(factory.Created.Single(), client);
        Assert.True(service.IsConnected);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task EnsureConnectedTimesOutWithoutConnection()
    {
        var connectGate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var (service, factory) = CreateWithFake(UseFastOptions);
        factory.CreateClient = () =>
            new FakeDiscordGatewayClient { ConnectHandler = _ => connectGate.Task };
        service.ReliabilityOptions.EnsureConnectedTimeout = TimeSpan.FromMilliseconds(50);
        var ct = TestContext.Current.CancellationToken;

        var client = await service
            .EnsureConnectedClientAsync(ct)
            .WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Null(client);
        Assert.False(service.IsConnected);
        connectGate.TrySetCanceled(ct);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task SupervisorDetectsSessionLossAndReconnectsUsingRealSignals()
    {
        var reconnectStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var reconnectGate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var (service, factory) = CreateWithFake(UseFastOptions);
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        var client = factory.Created.Single();
        client.ReconnectHandler = async self =>
        {
            reconnectStarted.TrySetResult();
            await reconnectGate.Task;
            self.IsSessionConnected = true;
            self.LatencyMs = 30;
            self.EventsReceived++;
        };

        client.IsSessionConnected = false;

        await WaitUntilAsync(() =>
            service.GetGatewayStatus() is { State: DiscordGatewayConnectionState.Reconnecting }
        );
        Assert.Equal("session-not-connected", service.GetGatewayStatus().LastDisconnectReason);
        await reconnectStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.False(service.IsConnected);
        reconnectGate.TrySetResult();

        await WaitUntilAsync(() => service.IsConnected);
        Assert.Equal(1, client.ReconnectCalls);
        Assert.Equal(DiscordGatewayConnectionState.Connected, service.GetGatewayStatus().State);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task WatchdogDetectsHeartbeatTimeoutByPolling()
    {
        var reconnectGate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var (service, factory) = CreateWithFake(options =>
        {
            UseFastOptions(options);
            options.HeartbeatInterval = TimeSpan.FromMilliseconds(50);
            options.MissedHeartbeatsBeforeReconnect = 2;
            options.WatchdogPollInterval = TimeSpan.FromMilliseconds(20);
            options.ReconnectTimeout = TimeSpan.FromSeconds(5);
        });
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        var client = factory.Created.Single();
        client.ReconnectHandler = _ => reconnectGate.Task;

        await WaitUntilAsync(() =>
            service.GetGatewayStatus()
                is {
                    State: DiscordGatewayConnectionState.Reconnecting,
                    LastDisconnectReason: "heartbeat-timeout"
                }
        );

        await service.StopAsync(ct);
        reconnectGate.TrySetCanceled(ct);
        Assert.False(service.IsSupervisorRunning);
    }

    [Fact]
    public async Task TokenCheckUnauthorizedMovesGatewayToFaultedWithRebuild()
    {
        var created = 0;
        var (service, factory) = CreateWithFake(options =>
        {
            UseFastOptions(options);
            options.TokenCheckInterval = TimeSpan.Zero;
            options.InitialReconnectDelay = TimeSpan.FromSeconds(5);
        });
        factory.CreateClient = () =>
        {
            var client = new FakeDiscordGatewayClient();
            if (Interlocked.Increment(ref created) == 1)
            {
                client.VerifyTokenHandler = (_, _) =>
                    throw new HttpRequestException(
                        "401 Unauthorized",
                        null,
                        HttpStatusCode.Unauthorized
                    );
            }
            else
            {
                client.ConnectHandler = _ =>
                    throw new HttpRequestException(
                        "401 Unauthorized",
                        null,
                        HttpStatusCode.Unauthorized
                    );
            }

            return client;
        };
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() =>
            service.GetGatewayStatus()
                is {
                    State: DiscordGatewayConnectionState.Faulted,
                    LastDisconnectReason: "token-unauthorized"
                }
            && factory.Created.Count >= 2
            && factory.Created[0].Disposed
        );

        Assert.True(factory.Created[0].VerifyTokenCalls >= 1);
        Assert.True(factory.Created[0].Disposed);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task TokenCheckNetworkErrorDoesNotRebuildOrDisconnect()
    {
        var verifyCalls = 0;
        var verifyAttempted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var (service, factory) = CreateWithFake(options =>
        {
            UseFastOptions(options);
            options.TokenCheckInterval = TimeSpan.FromMilliseconds(100);
        });
        factory.CreateClient = () =>
            new FakeDiscordGatewayClient
            {
                VerifyTokenHandler = (_, _) =>
                {
                    Interlocked.Increment(ref verifyCalls);
                    verifyAttempted.TrySetResult();
                    throw new HttpRequestException("network down");
                },
            };
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        await verifyAttempted.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        await Task.Delay(50, ct);

        Assert.Single(factory.Created);
        Assert.True(service.IsConnected);
        Assert.Equal(DiscordGatewayConnectionState.Connected, service.GetGatewayStatus().State);
        Assert.Equal(0, factory.Created[0].ReconnectCalls);
        Assert.Equal(0, factory.Created[0].DisposeCalls);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task ConnectFailureSanitizesTokenInLogsAndActivities()
    {
        const string token = "super.secret.bot-token-1234567890";
        var logger = new RecordingLogger<DiscordGatewayService>();
        var activities = new Mock<IBusinessActivityLogger>();
        var factory = new FakeDiscordGatewayClientFactory();
        factory.CreateClient = () =>
            new FakeDiscordGatewayClient
            {
                ConnectHandler = _ =>
                    throw new HttpRequestException(
                        $"boom {token} https://discord.com/api/v10?token={token}"
                    ),
            };
        var service = new DiscordGatewayService(
            Options.Create(new DiscordConfig { Token = token }),
            activities.Object,
            logger
        )
        {
            ClientFactory = factory,
        };
        UseFastOptions(service.ReliabilityOptions);
        service.ReliabilityOptions.InitialReconnectDelay = TimeSpan.FromSeconds(5);
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.GetGatewayStatus().LastError is not null);

        Assert.NotEmpty(logger.Entries);
        Assert.All(
            logger.Entries,
            entry =>
            {
                Assert.DoesNotContain(token, entry.Message, StringComparison.Ordinal);
                Assert.Null(entry.Exception);
            }
        );
        Assert.All(
            activities
                .Invocations.Where(invocation =>
                    invocation.Method.Name == nameof(IBusinessActivityLogger.Log)
                    && invocation.Arguments.Count > 0
                )
                .Select(invocation => (BusinessActivity)invocation.Arguments[0]),
            activity =>
            {
                Assert.DoesNotContain(token, activity.Summary, StringComparison.Ordinal);
                if (activity.Metadata is not null)
                {
                    Assert.All(
                        activity.Metadata.Values,
                        value =>
                            Assert.DoesNotContain(
                                token,
                                value ?? string.Empty,
                                StringComparison.Ordinal
                            )
                    );
                }
            }
        );
        activities.Verify(
            loggerMock => loggerMock.Log(It.IsAny<BusinessActivity>(), It.IsAny<Exception>()),
            Times.Never
        );
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task ChannelMessagesThrowWhenGatewayUnavailable()
    {
        await Assert.ThrowsAsync<DiscordGatewayUnavailableException>(() =>
            _service.GetChannelMessagesAsync(10, 0, 50, TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task SoftReconnectIgnoresMetricChangeBeforeReconnectStart()
    {
        var reconnectGate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var (service, _) = CreateWithFake(options =>
        {
            UseFastOptions(options);
            options.ReconnectTimeout = TimeSpan.FromMilliseconds(100);
        });
        var client = new FakeDiscordGatewayClient
        {
            LatencyMs = 25,
            EventsReceived = 1,
            ReconnectHandler = _ => reconnectGate.Task,
        };
        InvokePrivate(service, "ResetSamplingBaseline", client);

        // Изменение, случившееся после прошлого опроса, но до старта reconnect.
        client.LatencyMs = 40;
        client.EventsReceived = 5;

        var result = await InvokePrivateAsync<bool>(
            service,
            "TrySoftReconnectAsync",
            client,
            TestContext.Current.CancellationToken
        );

        Assert.False(result);
        Assert.Equal(1, client.ReconnectCalls);
        reconnectGate.TrySetCanceled(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SoftReconnectRequiresSessionAliveEvenWhenMetricsChange()
    {
        var reconnectGate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var (service, _) = CreateWithFake(options =>
        {
            UseFastOptions(options);
            options.ReconnectTimeout = TimeSpan.FromMilliseconds(100);
        });
        var client = new FakeDiscordGatewayClient
        {
            LatencyMs = 25,
            EventsReceived = 1,
            IsSessionConnected = false,
            ReconnectHandler = self =>
            {
                self.LatencyMs = 40;
                self.EventsReceived += 5;
                return reconnectGate.Task;
            },
        };
        InvokePrivate(service, "ResetSamplingBaseline", client);

        var result = await InvokePrivateAsync<bool>(
            service,
            "TrySoftReconnectAsync",
            client,
            TestContext.Current.CancellationToken
        );

        Assert.False(result);
        Assert.Equal(1, client.ReconnectCalls);
        reconnectGate.TrySetCanceled(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SoftReconnectWithoutSessionLivenessDoesNotMarkConnected()
    {
        var reconnectGate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var (service, factory) = CreateWithFake(options =>
        {
            UseFastOptions(options);
            options.ReconnectTimeout = TimeSpan.FromSeconds(5);
        });
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        var client = factory.Created.Single();
        client.ReconnectHandler = self =>
        {
            self.LatencyMs = 40;
            self.EventsReceived += 5;
            return reconnectGate.Task;
        };

        client.IsSessionConnected = false;
        await WaitUntilAsync(() => client.ReconnectCalls == 1);
        await Task.Delay(100, ct);

        var snapshot = service.GetGatewayStatus();
        Assert.NotEqual(DiscordGatewayConnectionState.Connected, snapshot.State);
        Assert.Equal(1, client.ReconnectCalls);
        Assert.Equal(1, snapshot.ReconnectAttempts);
        Assert.True(snapshot.LastConnectedAtUtc is not null);

        reconnectGate.TrySetCanceled(ct);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task TokenCheckTimeoutCancelsHungRequest()
    {
        var tokenObserved = new TaskCompletionSource<CancellationToken>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var (service, factory) = CreateWithFake(options =>
        {
            UseFastOptions(options);
            options.TokenCheckInterval = TimeSpan.FromMilliseconds(100);
            options.TokenCheckTimeout = TimeSpan.FromMilliseconds(50);
        });
        factory.CreateClient = () =>
            new FakeDiscordGatewayClient
            {
                VerifyTokenHandler = async (_, token) =>
                {
                    tokenObserved.TrySetResult(token);
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                },
            };
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        var token = await tokenObserved.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        await WaitUntilAsync(() => token.IsCancellationRequested);

        Assert.True(service.IsConnected);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task InitialConnectFailureCountsAttemptAndUsesOneSecondBackoff()
    {
        var time = new ManualTimeProvider();
        var factory = new FakeDiscordGatewayClientFactory(() =>
            new FakeDiscordGatewayClient
            {
                ConnectHandler = _ => throw new HttpRequestException("network down"),
            }
        );
        var service = new DiscordGatewayService(
            Options.Create(new DiscordConfig { Token = "test-token" }),
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<DiscordGatewayService>.Instance,
            time
        )
        {
            ClientFactory = factory,
        };
        service.ReliabilityOptions.WatchdogPollInterval = TimeSpan.FromMilliseconds(10);
        service.ReliabilityOptions.InitialReconnectDelay = TimeSpan.FromSeconds(1);
        service.ReliabilityOptions.MaxReconnectDelay = TimeSpan.FromSeconds(60);
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.GetGatewayStatus().LastError is not null);
        var snapshot = service.GetGatewayStatus();

        Assert.Equal(1, snapshot.ReconnectAttempts);
        Assert.Equal(TimeSpan.FromSeconds(1), snapshot.NextReconnectAtUtc!.Value - time.UtcNow);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task ManualReconnectForceRebuildsClientAndInvokesConnectionHandlers()
    {
        var (service, factory) = CreateWithFake(UseFastOptions);
        var connectionEvents = 0;
        service.RegisterConnectionEstablishedHandler(() =>
        {
            Interlocked.Increment(ref connectionEvents);
            return Task.CompletedTask;
        });
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        var first = factory.Created.Single();

        var result = await service
            .ReconnectWithRebuildAsync(ct)
            .WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.True(result.Success);
        Assert.Null(result.Error);
        Assert.Equal(DiscordGatewayConnectionState.Connected, result.Status.State);
        Assert.True(first.Disposed);
        Assert.Equal(0, first.ReconnectCalls);
        Assert.Equal(2, factory.Created.Count);
        Assert.True(service.IsConnected);
        Assert.True(connectionEvents >= 2);
        Assert.NotNull(service.GetGatewayStatus().LastConnectedAtUtc);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task ParallelManualReconnectsCoalesceIntoOneRebuild()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var created = 0;
        var (service, factory) = CreateWithFake(UseFastOptions);
        factory.CreateClient = () =>
        {
            var client = new FakeDiscordGatewayClient();
            if (Interlocked.Increment(ref created) == 2)
            {
                client.ConnectHandler = async self =>
                {
                    await gate.Task;
                    await FakeDiscordGatewayClient.DefaultConnect(self);
                };
            }

            return client;
        };
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        var first = service.ReconnectWithRebuildAsync(ct);
        await WaitUntilAsync(() => factory.Created.Count == 2);
        var second = service.ReconnectWithRebuildAsync(ct);
        await Task.Delay(30, ct);

        Assert.False(second.IsCompleted);
        Assert.Equal(2, factory.Created.Count);

        gate.TrySetResult();
        var results = await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.All(results, result => Assert.True(result.Success));
        Assert.Equal(2, factory.Created.Count);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task ManualReconnectTimesOutWhenConnectDoesNotFinish()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var created = 0;
        var (service, factory) = CreateWithFake(options =>
        {
            UseFastOptions(options);
            options.ManualReconnectTimeout = TimeSpan.FromMilliseconds(80);
        });
        factory.CreateClient = () =>
        {
            var client = new FakeDiscordGatewayClient();
            if (Interlocked.Increment(ref created) == 2)
            {
                client.ConnectHandler = _ => gate.Task;
            }

            return client;
        };
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        var result = await service
            .ReconnectWithRebuildAsync(ct)
            .WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.False(result.Success);
        Assert.Contains("не завершилось", result.Error!, StringComparison.Ordinal);
        gate.TrySetException(new InvalidOperationException("test release"));
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task StopDuringManualReconnectCompletesRequestAndStopsSupervisor()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var created = 0;
        var (service, factory) = CreateWithFake(options =>
        {
            UseFastOptions(options);
            options.ManualReconnectTimeout = TimeSpan.FromSeconds(10);
        });
        factory.CreateClient = () =>
        {
            var client = new FakeDiscordGatewayClient();
            if (Interlocked.Increment(ref created) == 2)
            {
                client.ConnectHandler = _ => gate.Task;
            }

            return client;
        };
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        var manual = service.ReconnectWithRebuildAsync(ct);
        await WaitUntilAsync(() => factory.Created.Count == 2);
        await service.StopAsync(ct).WaitAsync(TimeSpan.FromSeconds(5), ct);
        // StopAsync уже сбросил _stopping: ручной запрос всё равно должен
        // завершиться по факту остановки, а не ждать ManualReconnectTimeout.
        await Task.Delay(TimeSpan.FromMilliseconds(50), ct);
        var result = await manual.WaitAsync(TimeSpan.FromSeconds(5), ct);

        gate.TrySetCanceled(ct);
        Assert.False(result.Success);
        Assert.Contains("остановлен", result.Error!, StringComparison.Ordinal);
        Assert.False(service.IsSupervisorRunning);
    }

    [Fact]
    public async Task ProbeLivenessRefreshesHeartbeatForCurrentClient()
    {
        var time = new ManualTimeProvider();
        var (service, _) = CreateWithFake(UseFastOptions, timeProvider: time);
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        var connectedAt = service.GetGatewayStatus().LastHeartbeatAtUtc;
        time.UtcNow = time.UtcNow.AddSeconds(15);

        service.NotifyHealthProbeSucceeded(service.ConnectionGeneration);

        Assert.Equal(time.UtcNow, service.GetGatewayStatus().LastHeartbeatAtUtc);
        Assert.NotEqual(connectedAt, service.GetGatewayStatus().LastHeartbeatAtUtc);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task ProbeFailureMarksConnectionLostAndRecovers()
    {
        var reconnectGate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var (service, factory) = CreateWithFake(UseFastOptions);
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        var client = factory.Created.Single();
        client.ReconnectHandler = _ => reconnectGate.Task;

        service.NotifyHealthProbeFailed(service.ConnectionGeneration, "не вернулось через gateway");

        await WaitUntilAsync(() =>
            service.GetGatewayStatus()
                is {
                    State: DiscordGatewayConnectionState.Reconnecting,
                    LastDisconnectReason: "probe-timeout"
                }
        );
        Assert.False(service.IsConnected);
        client.IsSessionConnected = true;
        client.LatencyMs = 25;
        client.EventsReceived++;
        reconnectGate.TrySetResult();
        await WaitUntilAsync(() => service.IsConnected);
        Assert.Equal(1, client.ReconnectCalls);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task ProbeUnauthorizedFaultsGatewayAndForcesRebuild()
    {
        var created = 0;
        var (service, factory) = CreateWithFake(UseFastOptions);
        factory.CreateClient = () =>
        {
            var client = new FakeDiscordGatewayClient();
            if (Interlocked.Increment(ref created) > 1)
            {
                client.ConnectHandler = _ =>
                    throw new HttpRequestException(
                        "401 Unauthorized",
                        null,
                        HttpStatusCode.Unauthorized
                    );
            }

            return client;
        };
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        var first = factory.Created.Single();

        service.NotifyHealthProbeUnauthorized(service.ConnectionGeneration);

        await WaitUntilAsync(() =>
            service.GetGatewayStatus()
                is {
                    State: DiscordGatewayConnectionState.Faulted,
                    LastDisconnectReason: "token-unauthorized"
                }
            && first.Disposed
            && factory.Created.Count >= 2
        );
        Assert.Equal(0, first.ReconnectCalls);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task StaleProbeFailureAfterSoftReconnectDoesNotDropCurrentConnection()
    {
        var (service, factory) = CreateWithFake(UseFastOptions);
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        var client = factory.Created.Single();
        var staleGeneration = service.ConnectionGeneration;

        client.IsSessionConnected = false;
        await WaitUntilAsync(() =>
            service.IsConnected && service.ConnectionGeneration != staleGeneration
        );
        Assert.Equal(1, client.ReconnectCalls);
        Assert.Single(factory.Created);

        service.NotifyHealthProbeFailed(staleGeneration, "старая проба");
        service.NotifyHealthProbeUnauthorized(staleGeneration, "старый 401");
        await Task.Delay(50, ct);

        Assert.True(service.IsConnected);
        Assert.Equal(1, client.ReconnectCalls);
        Assert.Single(factory.Created);
        var status = service.GetGatewayStatus();
        Assert.Equal(DiscordGatewayConnectionState.Connected, status.State);
        Assert.NotEqual("probe-timeout", status.LastDisconnectReason);
        Assert.NotEqual("token-unauthorized", status.LastDisconnectReason);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task StaleProbeSignalsAfterNewClientReconnectAreIgnored()
    {
        var time = new ManualTimeProvider();
        var (service, factory) = CreateWithFake(UseFastOptions, timeProvider: time);
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        var staleGeneration = service.ConnectionGeneration;

        var result = await service
            .ReconnectWithRebuildAsync(ct)
            .WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.True(result.Success);
        Assert.Equal(2, factory.Created.Count);

        var heartbeat = service.GetGatewayStatus().LastHeartbeatAtUtc;
        time.UtcNow = time.UtcNow.AddSeconds(15);
        service.NotifyHealthProbeSucceeded(staleGeneration);
        Assert.Equal(heartbeat, service.GetGatewayStatus().LastHeartbeatAtUtc);

        service.NotifyHealthProbeSucceeded(service.ConnectionGeneration);
        Assert.Equal(time.UtcNow, service.GetGatewayStatus().LastHeartbeatAtUtc);

        service.NotifyHealthProbeFailed(staleGeneration, "старая проба");
        service.NotifyHealthProbeUnauthorized(staleGeneration, "старый 401");
        await Task.Delay(50, ct);

        Assert.True(service.IsConnected);
        Assert.Equal(DiscordGatewayConnectionState.Connected, service.GetGatewayStatus().State);
        Assert.Equal(2, factory.Created.Count);
        Assert.Same(factory.Created[1], await service.EnsureConnectedClientAsync(ct));
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task ManualReconnectDuringInFlightSoftReconnectStillRebuildsClient()
    {
        var reconnectGate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var (service, factory) = CreateWithFake(UseFastOptions);
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);
        var first = factory.Created.Single();
        first.ReconnectHandler = async self =>
        {
            await reconnectGate.Task;
            await FakeDiscordGatewayClient.DefaultReconnect(self);
        };

        first.IsSessionConnected = false;
        await WaitUntilAsync(() => first.ReconnectCalls == 1);
        Assert.False(service.IsConnected);

        var manual = service.ReconnectWithRebuildAsync(ct);
        await Task.Delay(30, ct);
        reconnectGate.TrySetResult();

        var result = await manual.WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.True(result.Success);
        Assert.Equal(1, first.ReconnectCalls);
        Assert.True(first.Disposed);
        Assert.Equal(2, factory.Created.Count);
        Assert.True(service.IsConnected);
        await service.StopAsync(ct);
    }

    [Fact]
    public async Task FailingConnectionHandlerDoesNotBreakConnection()
    {
        var logger = new RecordingLogger<DiscordGatewayService>();
        var (service, _) = CreateWithFake(UseFastOptions, logger: logger);
        service.RegisterConnectionEstablishedHandler(() =>
            throw new InvalidOperationException("handler failed")
        );
        var ct = TestContext.Current.CancellationToken;

        await service.StartAsync(ct);
        await WaitUntilAsync(() => service.IsConnected);

        Assert.True(service.IsConnected);
        Assert.Contains(
            logger.Entries,
            entry =>
                entry.Level == LogLevel.Error
                && entry.Message.Contains("обработчика подключения", StringComparison.Ordinal)
        );
        await service.StopAsync(ct);
    }

    private static (
        DiscordGatewayService Service,
        FakeDiscordGatewayClientFactory Factory
    ) CreateWithFake(
        Action<DiscordGatewayReliabilityOptions>? configureOptions = null,
        IBusinessActivityLogger? activities = null,
        ILogger<DiscordGatewayService>? logger = null,
        TimeProvider? timeProvider = null
    )
    {
        var factory = new FakeDiscordGatewayClientFactory();
        var service = new DiscordGatewayService(
            Options.Create(new DiscordConfig { Token = "test-token" }),
            activities ?? Mock.Of<IBusinessActivityLogger>(),
            logger ?? NullLogger<DiscordGatewayService>.Instance,
            timeProvider
        )
        {
            ClientFactory = factory,
        };
        configureOptions?.Invoke(service.ReliabilityOptions);
        return (service, factory);
    }

    private static void UseFastOptions(DiscordGatewayReliabilityOptions options)
    {
        options.WatchdogPollInterval = TimeSpan.FromMilliseconds(10);
        options.ConnectTimeout = TimeSpan.FromMilliseconds(500);
        options.ConnectConfirmationTimeout = TimeSpan.FromMilliseconds(500);
        options.ReconnectTimeout = TimeSpan.FromMilliseconds(500);
        options.EnsureConnectedTimeout = TimeSpan.FromMilliseconds(500);
        options.InitialReconnectDelay = TimeSpan.FromMilliseconds(10);
        options.TokenCheckInterval = TimeSpan.FromMinutes(10);
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Условие не наступило за отведённое время.");
            }

            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    private static DiscordHistoryMessage History(ulong id, ulong? reference, bool own = true) =>
        new(
            id,
            1,
            10,
            "general",
            1000,
            "testoviibot",
            "Testovii",
            true,
            reference,
            "https://fixupx.com/i/status/1",
            new DateTimeOffset(2026, 12, 14, 3, 10, 0, TimeSpan.Zero),
            false,
            own
        );

    /// <summary>
    /// Обработчики событий приватные и вызываются Discord: в тесте они
    /// вызываются напрямую. Клиент и аргументы передаются нулевыми — зарегистрированные
    /// обработчики их не читают, а настоящие типы Discord требуют живого клиента.
    /// </summary>
    private Task InvokeAsync(string method) =>
        (Task)
            typeof(DiscordGatewayService)
                .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(_service, [null, null])!;

    private static void InvokePrivate(
        DiscordGatewayService service,
        string method,
        params object?[] arguments
    ) =>
        typeof(DiscordGatewayService)
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(service, arguments);

    private static Task<T> InvokePrivateAsync<T>(
        DiscordGatewayService service,
        string method,
        params object?[] arguments
    ) =>
        (Task<T>)
            typeof(DiscordGatewayService)
                .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(service, arguments)!;

    private static DiscordGatewayService Create(
        string token,
        IBusinessActivityLogger? activity = null
    ) =>
        new(
            Options.Create(new DiscordConfig { Token = token }),
            activity ?? Mock.Of<IBusinessActivityLogger>(),
            NullLogger<DiscordGatewayService>.Instance
        );
}
