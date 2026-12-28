using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Tts;
using MARS.Platform.Infrastructure.Http;
using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel;
using MARS.Twitch.Api.Controllers;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.Connection;
using MARS.Twitch.Infrastructure.Services.EventSub;
using MARS.Twitch.Infrastructure.Services.PuntoSwitcher;
using MARS.Twitch.Infrastructure.Services.ServerStats;
using MARS.Twitch.Infrastructure.Services.WeddingAnniversary;
using MARS.Twitch.Tests.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Tests.Controllers;

/// <summary>
/// Статистика сервера.
///
/// Эндпоинт показывает оператору состояние стенда: память, время работы,
/// подключение чата Twitch, аудиоконтроллера, TTS и Discord. Если он начнёт
/// врать о подключении, у оператора не будет чем проверять работу сервисов.
/// </summary>
public class ServerStatsControllerTests
{
    private readonly Mock<ITwitchConnectionState> _connection = new();
    private readonly Mock<IPuntoSwitcherService> _punto = new();
    private readonly Mock<WeddingAnniversaryService> _anniversary = new();
    private readonly Mock<EventSubService> _eventSub = new();
    private readonly Mock<IAudioControllerClient> _audioController = new();
    private readonly Mock<ITtsApi> _tts = new();
    private readonly Mock<IDiscordStatusClient> _discord = new();
    private readonly ServerStatsController _controller;

    public ServerStatsControllerTests()
    {
        // Менеджер подключения и служба EventSub создают клиентов TwitchLib, поэтому
        // подменяются только те их члены, которые читает снимок статистики.
        var tokenService = TwitchTokenServiceStub.Create(new TwitchTestDbContextFactory());
        _eventSub = new Mock<EventSubService>(
            Mock.Of<ITwitchAPI>(),
            NullLogger<EventSubService>.Instance,
            tokenService,
            Mock.Of<Microsoft.Extensions.Hosting.IHostApplicationLifetime>(),
            OfflineEventSub.Create()
        );
        _anniversary = new Mock<WeddingAnniversaryService>(
            new TwitchTestDbContextFactory(),
            Mock.Of<IMarsGrpcClient>(),
            NullLogger<WeddingAnniversaryService>.Instance
        );
        _anniversary
            .Setup(service => service.GetNearestAnniversaryAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((NearestAnniversaryDto?)null);
        _eventSub.SetupGet(service => service.IsWebSocketConnected).Returns(true);
        _connection.SetupGet(service => service.IsConnected).Returns(true);
        _punto.SetupGet(service => service.IsFilterEnabled).Returns(false);

        _audioController
            .Setup(client => client.CheckHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _tts.Setup(client => client.GetStatusAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TtsStatus(FilterEnabled: true, ConnectedClients: 1));
        _discord
            .Setup(client => client.GetStatusAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new DiscordStatus(
                    true,
                    new DiscordRelayStatus(true, true, true, true, true, true, null),
                    State: "Connected",
                    LastConnectedAtUtc: new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.Zero),
                    LastHeartbeatAtUtc: new DateTimeOffset(2026, 12, 25, 10, 0, 30, TimeSpan.Zero),
                    LastHeartbeatLatencyMs: 42,
                    ReconnectAttempts: 1,
                    HealthCheckConfigured: true,
                    HealthCheckState: "Succeeded",
                    HealthCheckLastLatencyMs: 35,
                    HealthCheckLastError: null
                )
            );

        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.Tts).Returns(_tts.Object);

        var snapshotService = new ServerStatsSnapshotService(
            _eventSub.Object,
            _connection.Object,
            _anniversary.Object,
            _punto.Object,
            _audioController.Object,
            grpc.Object,
            _discord.Object,
            tokenService,
            NullLogger<ServerStatsSnapshotService>.Instance
        );

        _controller = new ServerStatsController(
            NullLogger<ServerStatsController>.Instance,
            snapshotService
        );
    }

    /// <summary>
    /// Статистика отдаётся как успешный результат с реальными числами процесса:
    /// оператор видит фактическое потребление памяти и время работы.
    /// </summary>
    [Fact]
    public async Task StatsDescribeRunningProcess()
    {
        var response = await _controller.GetStats(TestContext.Current.CancellationToken);

        var result = Assert.IsType<OkObjectResult>(response.Result).Value;
        var payload = Assert.IsType<OperationResult<ServerStatsResponse>>(result);

        Assert.True(payload.Success);
        Assert.NotNull(payload.Result);
        Assert.True(payload.Result.ThreadCount > 0);
        Assert.True(payload.Result.MemoryWorkingSetBytes > 0);
        Assert.True(payload.Result.UptimeSeconds >= 0);
        Assert.True(payload.Result.GeneratedAtUtc > DateTimeOffset.MinValue);
        Assert.False(string.IsNullOrWhiteSpace(payload.Result.Version));
        Assert.DoesNotContain("+", payload.Result.Version);
    }

    /// <summary>
    /// Состояние чата и фильтра попадает в ответ: по нему оператор видит, что
    /// подключение Twitch живо, а фильтр выключен.
    /// </summary>
    [Fact]
    public async Task StatsReportConnectionAndFilterState()
    {
        var response = await _controller.GetStats(TestContext.Current.CancellationToken);

        var payload = Assert.IsType<OperationResult<ServerStatsResponse>>(
            Assert.IsType<OkObjectResult>(response.Result).Value
        );

        Assert.True(payload.Result!.IsEventSubConnected);
        Assert.True(payload.Result.IsTwitchChatConnected);
        Assert.False(payload.Result.IsPuntoSwitcherEnabled);
    }

    /// <summary>
    /// Флаги внешних сервисов берутся из реальных источников, а не остаются
    /// значением по умолчанию: карточки панели должны «ожить».
    /// </summary>
    [Fact]
    public async Task StatsReportAudioTtsAndDiscordState()
    {
        var response = await _controller.GetStats(TestContext.Current.CancellationToken);

        var payload = Assert.IsType<OperationResult<ServerStatsResponse>>(
            Assert.IsType<OkObjectResult>(response.Result).Value
        );

        Assert.True(payload.Result!.IsAudioControllerConnected);
        Assert.True(payload.Result.IsTtsConnected);
        Assert.True(payload.Result.IsTtsFilterEnabled);
        Assert.True(payload.Result.IsDiscordTtsRelayEnabled);
        Assert.Equal("routing-active", payload.Result.DiscordRelayState);
        Assert.True(payload.Result.DiscordGatewayConnected);
        Assert.Equal("Connected", payload.Result.DiscordGatewayState);
        Assert.Equal(42, payload.Result.DiscordGatewayLastHeartbeatLatencyMs);
        Assert.Equal(1, payload.Result.DiscordGatewayReconnectAttempts);
        Assert.True(payload.Result.DiscordHealthCheckConfigured);
        Assert.Equal("Succeeded", payload.Result.DiscordHealthCheckState);
        Assert.Equal(35, payload.Result.DiscordHealthCheckLastLatencyMs);
        Assert.Null(payload.Result.DiscordHealthCheckLastError);
        Assert.NotNull(payload.Result.DiscordGatewayLastConnectedAtUtc);
        Assert.NotNull(payload.Result.DiscordGatewayLastHeartbeatAtUtc);
    }

    /// <summary>
    /// Ближайшая годовщина подставляется в ответ: без неё оператор не увидит
    /// напоминание, ради которого и открывает страницу.
    /// </summary>
    [Fact]
    public async Task StatsIncludeNearestAnniversary()
    {
        var anniversary = new NearestAnniversaryDto
        {
            TwitchId = "123456789",
            AnniversaryName = "день рождения канала",
            AnniversaryDate = new DateTime(2026, 6, 1),
            DisplayName = "зритель",
        };
        _anniversary
            .Setup(service => service.GetNearestAnniversaryAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(anniversary);

        var response = await _controller.GetStats(TestContext.Current.CancellationToken);

        var payload = Assert.IsType<OperationResult<ServerStatsResponse>>(
            Assert.IsType<OkObjectResult>(response.Result).Value
        );

        Assert.Equal("день рождения канала", payload.Result!.NearestWeddingAnniversaryName);
        Assert.Equal("зритель", payload.Result.NearestWeddingAnniversaryUser);
    }

    /// <summary>
    /// Ошибка чтения статистики не роняет эндпоинт: оператор видит сообщение об
    /// ошибке, а не 500.
    /// </summary>
    [Fact]
    public async Task FailureIsReportedAsResult()
    {
        _anniversary
            .Setup(service => service.GetNearestAnniversaryAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("база недоступна"));

        var response = await _controller.GetStats(TestContext.Current.CancellationToken);

        var payload = Assert.IsType<OperationResult<ServerStatsResponse>>(
            Assert.IsType<OkObjectResult>(response.Result).Value
        );

        Assert.False(payload.Success);
        Assert.Null(payload.Result);
    }
}
