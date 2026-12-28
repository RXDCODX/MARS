using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Tts;
using MARS.Platform.Infrastructure.Http;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Infrastructure.Services.Connection;
using MARS.Twitch.Infrastructure.Services.EventSub;
using MARS.Twitch.Infrastructure.Services.PuntoSwitcher;
using MARS.Twitch.Infrastructure.Services.ServerStats;
using MARS.Twitch.Infrastructure.Services.WeddingAnniversary;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Снимок статистики: до первого расчёта готового снимка нет — панель обязана
/// показать загрузку, а не нули, похожие на реальные данные.
/// </summary>
public sealed class ServerStatsSnapshotServiceTests
{
    [Fact]
    public void CurrentIsNullBeforeFirstRefresh()
    {
        using var factory = new TwitchTestDbContextFactory();
        var tokenService = TwitchTokenServiceStub.Create(factory);
        var eventSub = new Mock<EventSubService>(
            Mock.Of<ITwitchAPI>(),
            NullLogger<EventSubService>.Instance,
            tokenService,
            Mock.Of<IHostApplicationLifetime>(),
            OfflineEventSub.Create()
        );
        var anniversary = new Mock<WeddingAnniversaryService>(
            factory,
            Mock.Of<IMarsGrpcClient>(),
            NullLogger<WeddingAnniversaryService>.Instance
        );
        var service = new ServerStatsSnapshotService(
            eventSub.Object,
            Mock.Of<ITwitchConnectionState>(),
            anniversary.Object,
            Mock.Of<IPuntoSwitcherService>(),
            Mock.Of<IAudioControllerClient>(),
            Mock.Of<IMarsGrpcClient>(),
            Mock.Of<IDiscordStatusClient>(),
            tokenService,
            NullLogger<ServerStatsSnapshotService>.Instance
        );

        Assert.Null(service.Current);
    }

    [Fact]
    public async Task RefreshMapsChatLivenessDiagnostics()
    {
        using var factory = new TwitchTestDbContextFactory();
        var tokenService = TwitchTokenServiceStub.Create(factory);
        var eventSub = new Mock<EventSubService>(
            Mock.Of<ITwitchAPI>(),
            NullLogger<EventSubService>.Instance,
            tokenService,
            Mock.Of<IHostApplicationLifetime>(),
            OfflineEventSub.Create()
        );
        var anniversary = new Mock<WeddingAnniversaryService>(
            factory,
            Mock.Of<IMarsGrpcClient>(),
            NullLogger<WeddingAnniversaryService>.Instance
        );
        anniversary
            .Setup(service => service.GetNearestAnniversaryAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((NearestAnniversaryDto?)null);
        var audioController = new Mock<IAudioControllerClient>();
        audioController
            .Setup(client => client.CheckHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var tts = new Mock<ITtsApi>();
        tts.Setup(client => client.GetStatusAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TtsStatus(FilterEnabled: false, ConnectedClients: 0));
        var grpc = new Mock<IMarsGrpcClient>();
        grpc.SetupGet(client => client.Tts).Returns(tts.Object);
        var discord = new Mock<IDiscordStatusClient>();
        discord
            .Setup(client => client.GetStatusAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                new DiscordStatus(
                    true,
                    null,
                    HealthCheckConfigured: true,
                    HealthCheckChannelId: "123",
                    HealthCheckState: "Failed",
                    HealthCheckLastLatencyMs: 55,
                    HealthCheckConsecutiveFailures: 2,
                    HealthCheckLastError: "probe-timeout"
                )
            );
        var at = new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
        var liveness = new Mock<ITwitchChatLivenessState>();
        liveness
            .SetupGet(state => state.Snapshot)
            .Returns(
                new TwitchChatLivenessSnapshot
                {
                    LastProbeAtUtc = at.AddSeconds(2),
                    LastProbeSucceeded = false,
                    LastProbeError = "msg_ratelimit: slow down",
                    LastProbeLatencyMs = 42,
                    LastPingAtUtc = at,
                }
            );
        var service = new ServerStatsSnapshotService(
            eventSub.Object,
            Mock.Of<ITwitchConnectionState>(),
            anniversary.Object,
            Mock.Of<IPuntoSwitcherService>(),
            audioController.Object,
            grpc.Object,
            discord.Object,
            tokenService,
            NullLogger<ServerStatsSnapshotService>.Instance,
            liveness.Object
        );

        var snapshot = await service.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal(at.AddSeconds(2), snapshot.TwitchChatLastProbeAtUtc);
        Assert.False(snapshot.TwitchChatLastProbeSucceeded);
        Assert.Equal("msg_ratelimit: slow down", snapshot.TwitchChatLastProbeError);
        Assert.Equal(42, snapshot.TwitchChatLastProbeLatencyMs);
        Assert.Equal(at, snapshot.TwitchChatLastPingAtUtc);
        Assert.True(snapshot.DiscordHealthCheckConfigured);
        Assert.Equal("Failed", snapshot.DiscordHealthCheckState);
        Assert.Equal(55, snapshot.DiscordHealthCheckLastLatencyMs);
        Assert.Equal("probe-timeout", snapshot.DiscordHealthCheckLastError);
    }

    [Theory]
    [InlineData("1.0.0+abc1234", "1.0.0")]
    [InlineData("0.0.0-dev", "0.0.0-dev")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void VersionDropsBuildMetadata(string? informationalVersion, string expected)
    {
        Assert.Equal(expected, ServerStatsSnapshotService.NormalizeVersion(informationalVersion));
    }
}
