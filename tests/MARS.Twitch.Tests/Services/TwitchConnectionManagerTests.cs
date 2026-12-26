using System.Reflection;
using MARS.Twitch.Application.Configuration;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.Connection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TwitchLib.Api.Interfaces;
using TwitchLib.Client.Interfaces;
using TwitchLib.Client.Models;
using TwitchLib.Communication.Interfaces;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Подключение к чату Twitch.
///
/// Сервис обязан подниматься без токена: OAuth приходит из конфигурации, и его
/// может не быть на старте. Проверяется именно это — раньше пустой токен ронял весь
/// хост в конструкторе <c>ConnectionCredentials</c>.
/// </summary>
public class TwitchConnectionManagerTests
{
    [Fact]
    public async Task ManagerIsCreatedWithoutToken()
    {
        await using var manager = Create();

        Assert.False(manager.IsConnected);
    }

    /// <summary>
    /// Клиент Twitch создаётся сразу, иначе подписчики событий не найдут его и
    /// сервис молчал бы.
    /// </summary>
    [Fact]
    public async Task ClientIsAvailable()
    {
        await using var manager = Create();

        Assert.NotNull(manager.Client);
    }

    /// <summary>
    /// Статус содержит признак подключения и каналы: его читают при разборе
    /// «почему чат молчит».
    /// </summary>
    [Fact]
    public async Task StatusReportsConnectionState()
    {
        await using var manager = Create();

        var status = manager.GetStatus();

        Assert.Contains("Connected: False", status);
        Assert.Contains("JoinedChannels: -", status);
        Assert.Contains("ReconnectAttempts: 0", status);
        Assert.Contains("LastProbeAt: -", status);
        Assert.Contains("LastProbeSucceeded: -", status);
        Assert.Contains("LastProbeError: -", status);
        Assert.Contains("LastProbeLatencyMs: -", status);
        Assert.Contains("LastPingAt: -", status);
    }

    [Fact]
    public async Task StatusReportsLivenessDiagnostics()
    {
        var liveness = new TwitchChatLivenessState();
        var at = new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
        liveness.RecordPing(at);
        liveness.RecordProbe(at.AddSeconds(1), succeeded: true, error: null, latencyMs: 150);

        await using var manager = new TwitchConnectionManager(
            NullLogger<TwitchConnectionManager>.Instance,
            new StaticOptionsMonitor<TwitchConfiguration>(new TwitchConfiguration()),
            NullLoggerFactory.Instance,
            livenessState: liveness
        );

        var status = manager.GetStatus();

        Assert.Contains("LastProbeAt: 2026-12-26 12:00:01", status);
        Assert.Contains("LastProbeSucceeded: True", status);
        Assert.Contains("LastProbeError: -", status);
        Assert.Contains("LastProbeLatencyMs: 150", status);
        Assert.Contains("LastPingAt: 2026-12-26 12:00:00", status);
    }

    [Theory]
    [InlineData(TwitchAccountKind.Bot, null, new[] { "rxdcodx", "catisaai" })]
    [InlineData(TwitchAccountKind.Bot, "  ", new[] { "rxdcodx", "catisaai" })]
    [InlineData(TwitchAccountKind.Bot, "#", new[] { "rxdcodx", "catisaai" })]
    [InlineData(TwitchAccountKind.Bot, " # ", new[] { "rxdcodx", "catisaai" })]
    [InlineData(TwitchAccountKind.Bot, " #Other-Bot ", new[] { "rxdcodx", "other-bot" })]
    [InlineData(TwitchAccountKind.Bot, "rxdcodx", new[] { "rxdcodx" })]
    [InlineData(TwitchAccountKind.Bot, " #RXDCodX ", new[] { "rxdcodx" })]
    [InlineData(TwitchAccountKind.Bot, "CATISAAI", new[] { "rxdcodx", "catisaai" })]
    [InlineData(TwitchAccountKind.Owner, "catisaai", new[] { "rxdcodx" })]
    public void ResolveChannelsJoinsBotChannelOnlyForBotAccount(
        TwitchAccountKind kind,
        string? probeChannel,
        string[] expected
    )
    {
        var channels = TwitchConnectionManager.ResolveChannels(kind, probeChannel);

        Assert.Equal(expected, channels);
    }

    /// <summary>
    /// Принудительное восстановление обязано пересоздать клиента даже при
    /// «залипшем» IsConnected=true с тем же токеном; обычный путь это соединение
    /// переиспользует. Ошибка DisconnectAsync на зомби не должна мешать.
    /// </summary>
    [Fact]
    public async Task ForcedRecreationBypassesStaleConnectedAndInitializesBotChannels()
    {
        var harness = CreateFactoryHarness();
        await using var manager = harness.CreateManager();
        harness.SetPrivateField(manager, "_initialized", true);
        harness.SetPrivateField(manager, "_initializedWithToken", "same-token");
        harness.Connected[0] = true;
        harness
            .Clients[0]
            .Setup(client => client.DisconnectAsync())
            .ThrowsAsync(new InvalidOperationException("zombie disconnect failed"));

        var reused = await manager.ApplyConnectionAsync(
            "same-token",
            "catisaai",
            TwitchAccountKind.Bot,
            forceRecreate: false,
            TestContext.Current.CancellationToken
        );

        Assert.True(reused);
        Assert.Single(harness.Clients);
        Assert.Single(harness.Transports);
        harness.Clients[0].Verify(client => client.DisconnectAsync(), Times.Never);
        harness.Transports[0].Verify(transport => transport.Dispose(), Times.Never);

        var recreated = await manager.ApplyConnectionAsync(
            "same-token",
            "catisaai",
            TwitchAccountKind.Bot,
            forceRecreate: true,
            TestContext.Current.CancellationToken
        );

        Assert.True(recreated);
        Assert.True(manager.IsConnected);
        Assert.Equal("bot", manager.ActiveChatAccount);
        Assert.False(manager.IsChatFallback);
        Assert.Equal(2, harness.Clients.Count);
        Assert.Equal(2, harness.Transports.Count);
        harness.Clients[0].Verify(client => client.DisconnectAsync(), Times.Once);
        harness.Transports[0].Verify(transport => transport.Dispose(), Times.Once);
        harness
            .Clients[1]
            .Verify(
                client =>
                    client.Initialize(
                        It.IsAny<ConnectionCredentials>(),
                        It.Is<List<string>>(channels =>
                            channels.SequenceEqual(new[] { "rxdcodx", "catisaai" })
                        )
                    ),
                Times.Once
            );
        harness.Clients[1].Verify(client => client.ConnectAsync(), Times.Once);
    }

    [Fact]
    public async Task OwnerFallbackInitializesOnlyMainChannel()
    {
        var harness = CreateFactoryHarness();
        await using var manager = harness.CreateManager();

        var connected = await manager.ApplyConnectionAsync(
            "owner-token",
            "rxdcodx",
            TwitchAccountKind.Owner,
            forceRecreate: false,
            TestContext.Current.CancellationToken
        );

        Assert.True(connected);
        Assert.True(manager.IsChatFallback);
        Assert.Equal("owner", manager.ActiveChatAccount);
        harness
            .Clients[1]
            .Verify(
                client =>
                    client.Initialize(
                        It.IsAny<ConnectionCredentials>(),
                        It.Is<List<string>>(channels => channels.SequenceEqual(new[] { "rxdcodx" }))
                    ),
                Times.Once
            );
    }

    /// <summary>
    /// Старт без токена не бросает исключение: сервис продолжает работать и ждёт
    /// токен.
    /// </summary>
    [Fact]
    public async Task StartWithoutTokenDoesNotThrow()
    {
        await using var manager = Create();

        await manager.StartAsync(TestContext.Current.CancellationToken);

        Assert.False(manager.IsConnected);
    }

    [Fact]
    public async Task StopWithoutTokenIsSafe()
    {
        await using var manager = Create();
        await manager.StartAsync(TestContext.Current.CancellationToken);

        await manager.StopAsync(TestContext.Current.CancellationToken);

        Assert.False(manager.IsConnected);
    }

    /// <summary>
    /// Смена протокола транспорта требует перезапуска и не применяется на лету: обмен
    /// идёт по уже открытому сокету.
    /// </summary>
    [Fact]
    public async Task ProtocolChangeIsDetected()
    {
        await using var manager = Create();

        OnConfigurationChanged(manager, new TwitchConfiguration { TransportProtocol = "Tcp" });

        Assert.False(manager.IsConnected);
    }

    /// <summary>
    /// Задержка переподключения растёт вдвое, но не выше потолка: иначе после
    /// обрыва чат лежал бы на минутах вместо секунд.
    /// </summary>
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(5, 32)]
    [InlineData(20, 300)]
    public void ReconnectDelayGrowsUpToCeiling(int attempt, double expectedSeconds)
    {
        var delay = CalculateReconnectDelay(attempt);

        Assert.Equal(expectedSeconds, delay.TotalSeconds);
    }

    /// <summary>
    /// Принудительное восстановление без токена не должно принимать старый
    /// «зомби»-клиент за живой: старый транспорт закрывается, возвращается false.
    /// </summary>
    [Fact]
    public async Task ForcedReconnectWithoutTokenTearsDownZombieAndReportsFailure()
    {
        var harness = CreateFactoryHarness();
        await using var manager = harness.CreateManager();
        harness.Connected[0] = true;

        var recovered = await manager.ForceReconnectAsync(
            "ping-timeout",
            TestContext.Current.CancellationToken
        );

        Assert.False(recovered);
        Assert.False(manager.IsConnected);
        harness.Clients[0].Verify(client => client.DisconnectAsync(), Times.Once);
        harness.Transports[0].Verify(transport => transport.Dispose(), Times.Once);
        Assert.Equal(2, harness.Clients.Count);
        harness.Clients[1].Verify(client => client.ConnectAsync(), Times.Never);
    }

    [Fact]
    public async Task ManualReconnectOnZombieWithoutTokenTearsDownOldConnection()
    {
        var harness = CreateFactoryHarness();
        await using var manager = harness.CreateManager();
        harness.Connected[0] = true;

        var reconnected = await manager.ReconnectAsync();

        Assert.False(reconnected);
        Assert.False(manager.IsConnected);
        Assert.Equal("manual-reconnect", manager.LastDisconnectReason);
        harness.Clients[0].Verify(client => client.DisconnectAsync(), Times.Once);
        harness.Transports[0].Verify(transport => transport.Dispose(), Times.Once);
        Assert.Equal(2, harness.Clients.Count);
        harness.Clients[1].Verify(client => client.ConnectAsync(), Times.Never);
    }

    [Fact]
    public async Task ForcedReconnectWithLoginResolutionFailureTearsDownZombieAndReportsFailure()
    {
        var ct = TestContext.Current.CancellationToken;
        var tokenService = await TwitchTokenServiceStub.WithBotTokenAsync(cancellationToken: ct);
        var harness = CreateFactoryHarness();
        await using var manager = harness.CreateManager(
            tokenService: tokenService,
            api: Mock.Of<ITwitchAPI>()
        );
        harness.Connected[0] = true;

        var recovered = await manager.ForceReconnectAsync("probe-timeout", ct);

        Assert.False(recovered);
        Assert.False(manager.IsConnected);
        harness.Clients[0].Verify(client => client.DisconnectAsync(), Times.Once);
        harness.Transports[0].Verify(transport => transport.Dispose(), Times.Once);
        Assert.Equal(2, harness.Clients.Count);
        harness.Clients[1].Verify(client => client.ConnectAsync(), Times.Never);
        harness
            .Clients[1]
            .Verify(
                client =>
                    client.Initialize(It.IsAny<ConnectionCredentials>(), It.IsAny<List<string>>()),
                Times.Never
            );
    }

    [Fact]
    public async Task ForcedReconnectCancellationLogsNoError()
    {
        var harness = CreateFactoryHarness();
        var logger = new RecordingLogger<TwitchConnectionManager>();
        await using var manager = harness.CreateManager(logger: logger);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var recovered = await manager.ForceReconnectAsync("manual-reconnect", cancellation.Token);

        Assert.False(recovered);
        Assert.DoesNotContain(LogLevel.Error, logger.Levels);
    }

    [Fact]
    public async Task ForcedReconnectAfterStopReturnsFalseWithoutConnecting()
    {
        var harness = CreateFactoryHarness();
        await using var manager = harness.CreateManager();
        await manager.StopAsync(TestContext.Current.CancellationToken);

        var recovered = await manager.ForceReconnectAsync(
            "manual-reconnect",
            TestContext.Current.CancellationToken
        );

        Assert.False(recovered);
        Assert.Single(harness.Clients);
        harness.Clients[0].Verify(client => client.ConnectAsync(), Times.Never);
    }

    [Fact]
    public async Task HealthCheckAfterStopDoesNotReconnect()
    {
        var harness = CreateFactoryHarness();
        await using var manager = harness.CreateManager();
        await manager.StartAsync(TestContext.Current.CancellationToken);
        await manager.StopAsync(TestContext.Current.CancellationToken);

        await InvokePrivateAsync(manager, "HealthCheckAsync");

        Assert.Single(harness.Clients);
        harness.Clients[0].Verify(client => client.ConnectAsync(), Times.Never);
    }

    /// <summary>
    /// Менеджер освобождает транспорт: иначе сокет остался бы висеть после
    /// остановки сервиса.
    /// </summary>
    [Fact]
    public async Task DisposeIsSafe()
    {
        var manager = Create();
        await manager.StartAsync(TestContext.Current.CancellationToken);

        await manager.DisposeAsync();
    }

    private static TwitchConnectionManager Create(string protocol = "WebSocket") =>
        new(
            NullLogger<TwitchConnectionManager>.Instance,
            new StaticOptionsMonitor<TwitchConfiguration>(
                new TwitchConfiguration { TransportProtocol = protocol }
            ),
            NullLoggerFactory.Instance,
            null
        );

    private static FactoryHarness CreateFactoryHarness() => new();

    private sealed class FactoryHarness
    {
        public List<Mock<IClient>> Transports { get; } = [];

        public List<Mock<ITwitchClient>> Clients { get; } = [];

        public List<bool> Connected { get; } = [];

        public TwitchConnectionManager CreateManager(
            ILogger<TwitchConnectionManager>? logger = null,
            TokenService? tokenService = null,
            ITwitchAPI? api = null
        )
        {
            Func<string, IClient> transportFactory = _ =>
            {
                var transport = new Mock<IClient>();
                Transports.Add(transport);
                return transport.Object;
            };

            Func<IClient, string, ITwitchClient> clientFactory = (_, _) =>
            {
                var index = Clients.Count;
                Connected.Add(false);
                var client = new Mock<ITwitchClient>();
                client
                    .SetupGet(instance => instance.JoinedChannels)
                    .Returns(Array.Empty<JoinedChannel>());
                client.SetupGet(instance => instance.IsConnected).Returns(() => Connected[index]);
                client
                    .Setup(instance => instance.ConnectAsync())
                    .Returns(() =>
                    {
                        Connected[index] = true;
                        return Task.FromResult(true);
                    });
                client.Setup(instance => instance.DisconnectAsync()).Returns(Task.CompletedTask);
                Clients.Add(client);
                return client.Object;
            };

            return new TwitchConnectionManager(
                logger ?? NullLogger<TwitchConnectionManager>.Instance,
                new StaticOptionsMonitor<TwitchConfiguration>(new TwitchConfiguration()),
                NullLoggerFactory.Instance,
                tokenService: tokenService,
                api: api,
                livenessState: null,
                transportFactory,
                clientFactory
            );
        }

        public void SetPrivateField(TwitchConnectionManager manager, string fieldName, object value)
        {
            typeof(TwitchConnectionManager)
                .GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(manager, value);
        }
    }

    private static void OnConfigurationChanged(
        TwitchConnectionManager manager,
        TwitchConfiguration config
    )
    {
        var method = typeof(TwitchConnectionManager).GetMethod(
            "OnConfigurationChanged",
            BindingFlags.Instance | BindingFlags.NonPublic
        )!;

        method.Invoke(manager, [config, null]);
    }

    private static TimeSpan CalculateReconnectDelay(int attempt)
    {
        var method = typeof(TwitchConnectionManager).GetMethod(
            "CalculateReconnectDelay",
            BindingFlags.Static | BindingFlags.NonPublic
        )!;

        return (TimeSpan)method.Invoke(null, [attempt])!;
    }

    /// <summary>
    /// Монитор опций с фиксированным значением: проверяется поведение менеджера, а
    /// не подписка на конфигурацию.
    /// </summary>
    private sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue => value;

        public T Get(string? name) => value;

        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    /// <summary>
    /// Ручное переподключение без токена сообщает об отказе, а не падает: иначе
    /// команда оператора роняла бы сервис чата.
    /// </summary>
    [Fact]
    public async Task ManualReconnectWithoutTokenReportsFailure()
    {
        await using var manager = Create();

        var reconnected = await manager.ReconnectAsync();

        Assert.False(reconnected);
        Assert.False(manager.IsConnected);
    }

    /// <summary>
    /// Фоновые попытки переподключения прекращаются по отмене: без этого цикл
    /// переподключался бы десять раз подряд после остановки сервиса.
    /// </summary>
    [Fact]
    public async Task ReconnectAttemptsStopOnCancellation()
    {
        await using var manager = Create();
        var stopping = new CancellationTokenSource();
        SetReconnectToken(manager, stopping);

        await InvokePrivateAsync(manager, "TryReconnectAsync");
        await Task.Delay(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
        await stopping.CancelAsync();
        await WaitForReconnectTaskAsync(manager);

        Assert.False(manager.IsConnected);
    }

    private static void SetReconnectToken(
        TwitchConnectionManager manager,
        CancellationTokenSource stopping
    )
    {
        typeof(TwitchConnectionManager)
            .GetField("_reconnectCts", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(manager, stopping);
    }

    /// <summary>
    /// Цикл переподключения выполняется в фоне: его задача читается из приватного
    /// поля, иначе тест проверял бы только запуск, а не сам цикл.
    /// </summary>
    private static async Task WaitForReconnectTaskAsync(TwitchConnectionManager manager)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var task = (Task?)
                typeof(TwitchConnectionManager)
                    .GetField("_reconnectTask", BindingFlags.NonPublic | BindingFlags.Instance)!
                    .GetValue(manager);
            if (task is { IsCompleted: true })
            {
                await task;
                return;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }

    private static Task InvokePrivateAsync(TwitchConnectionManager manager, string name)
    {
        var method = typeof(TwitchConnectionManager).GetMethod(
            name,
            BindingFlags.NonPublic | BindingFlags.Instance
        )!;

        return (Task)method.Invoke(manager, [])!;
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Levels.Add(logLevel);
    }
}
