using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Http;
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
