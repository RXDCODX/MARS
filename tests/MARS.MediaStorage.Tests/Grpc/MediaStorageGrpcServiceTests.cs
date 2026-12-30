using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MARS.MediaStorage.Api.Rest.Grpc;
using MARS.MediaStorage.Application.Alerts;
using MARS.MediaStorage.Application.Downloads;
using MARS.MediaStorage.Application.RandomMemes;
using MARS.Shared.Contracts.MediaStorage;
using Moq;
using MediaModel = MARS.MediaStorage.Models;

namespace MARS.MediaStorage.Tests.Grpc;

public sealed class MediaStorageGrpcServiceTests
{
    private static (MediaStorageGrpcService Service, Mock<IAlertService> Alerts) CreateService()
    {
        var alerts = new Mock<IAlertService>();
        var playback = new Mock<IRandomMemePlaybackService>();
        var downloads = new Mock<IMediaDownloadJobService>();
        return (
            new MediaStorageGrpcService(alerts.Object, playback.Object, downloads.Object),
            alerts
        );
    }

    private static SyncTwitchRewardBindingsRequest Request(
        params (int Cost, string Guid)[] bindings
    )
    {
        var request = new SyncTwitchRewardBindingsRequest();
        request.Bindings.AddRange(
            bindings.Select(binding => new TwitchRewardBinding
            {
                PointsCost = binding.Cost,
                TwitchGuid = binding.Guid,
            })
        );
        return request;
    }

    [Fact]
    public async Task GetAllAlerts_CarriesVoiceActivationFlag()
    {
        var (service, alerts) = CreateService();
        alerts
            .Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                Alert("enabled", isVoiceActivationEnabled: true),
                Alert("disabled", isVoiceActivationEnabled: false),
            ]);

        var response = await service.GetAllAlerts(new Empty(), Mock.Of<ServerCallContext>());

        Assert.Equal(2, response.Alerts.Count);
        Assert.True(response.Alerts[0].MetaInfo.IsVoiceActivationEnabled);
        Assert.False(response.Alerts[1].MetaInfo.IsVoiceActivationEnabled);
    }

    private static MediaModel.MediaInfo Alert(string name, bool isVoiceActivationEnabled) =>
        new()
        {
            TextInfo = new MediaModel.MediaTextInfo { Text = name, TriggerWord = name },
            FileInfo = new MediaModel.MediaFileInfo
            {
                Type = MediaModel.MediaType.Image,
                FilePath = $"/Alerts/{name}.png",
                FileName = $"{name}.png",
                Extension = ".png",
            },
            PositionInfo = new MediaModel.MediaPositionInfo(),
            MetaInfo = new MediaModel.MediaMetaInfo
            {
                DisplayName = name,
                IsEnabled = true,
                IsVoiceActivationEnabled = isVoiceActivationEnabled,
            },
            StylesInfo = new MediaModel.MediaStylesInfo(),
        };

    [Fact]
    public async Task SyncTwitchRewardBindings_Передаёт_Словарь_И_Возвращает_Число_Обновлённых()
    {
        var (service, alerts) = CreateService();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        IReadOnlyDictionary<int, Guid>? received = null;
        alerts
            .Setup(x =>
                x.BindTwitchGuidsByCostAsync(
                    It.IsAny<IReadOnlyDictionary<int, Guid>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Callback<IReadOnlyDictionary<int, Guid>, CancellationToken>(
                (bindings, _) => received = bindings
            )
            .ReturnsAsync(2);

        var response = await service.SyncTwitchRewardBindings(
            Request((341, first.ToString()), (342, second.ToString())),
            Mock.Of<ServerCallContext>()
        );

        Assert.Equal(2, response.Updated);
        Assert.NotNull(received);
        Assert.Equal(2, received.Count);
        Assert.Equal(first, received[341]);
        Assert.Equal(second, received[342]);
        alerts.Verify(
            x =>
                x.BindTwitchGuidsByCostAsync(
                    It.IsAny<IReadOnlyDictionary<int, Guid>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task SyncTwitchRewardBindings_Пустой_Запрос_Не_Вызывает_Сервис()
    {
        var (service, alerts) = CreateService();

        var response = await service.SyncTwitchRewardBindings(
            new SyncTwitchRewardBindingsRequest(),
            Mock.Of<ServerCallContext>()
        );

        Assert.Equal(0, response.Updated);
        alerts.Verify(
            x =>
                x.BindTwitchGuidsByCostAsync(
                    It.IsAny<IReadOnlyDictionary<int, Guid>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public async Task SyncTwitchRewardBindings_Некорректная_Стоимость_Даёт_InvalidArgument(int cost)
    {
        var (service, alerts) = CreateService();

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            service.SyncTwitchRewardBindings(
                Request((cost, Guid.NewGuid().ToString())),
                Mock.Of<ServerCallContext>()
            )
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        alerts.Verify(
            x =>
                x.BindTwitchGuidsByCostAsync(
                    It.IsAny<IReadOnlyDictionary<int, Guid>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("")]
    public async Task SyncTwitchRewardBindings_Некорректный_TwitchGuid_Даёт_InvalidArgument(
        string twitchGuid
    )
    {
        var (service, alerts) = CreateService();

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            service.SyncTwitchRewardBindings(
                Request((341, twitchGuid)),
                Mock.Of<ServerCallContext>()
            )
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        alerts.Verify(
            x =>
                x.BindTwitchGuidsByCostAsync(
                    It.IsAny<IReadOnlyDictionary<int, Guid>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task SyncTwitchRewardBindings_Пустой_TwitchGuid_Даёт_InvalidArgument()
    {
        var (service, alerts) = CreateService();

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            service.SyncTwitchRewardBindings(
                Request((341, Guid.Empty.ToString())),
                Mock.Of<ServerCallContext>()
            )
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        alerts.Verify(
            x =>
                x.BindTwitchGuidsByCostAsync(
                    It.IsAny<IReadOnlyDictionary<int, Guid>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task SyncTwitchRewardBindings_Конфликт_Guid_Одной_Стоимости_Даёт_InvalidArgument()
    {
        var (service, alerts) = CreateService();

        var exception = await Assert.ThrowsAsync<RpcException>(() =>
            service.SyncTwitchRewardBindings(
                Request((341, Guid.NewGuid().ToString()), (341, Guid.NewGuid().ToString())),
                Mock.Of<ServerCallContext>()
            )
        );

        Assert.Equal(StatusCode.InvalidArgument, exception.StatusCode);
        alerts.Verify(
            x =>
                x.BindTwitchGuidsByCostAsync(
                    It.IsAny<IReadOnlyDictionary<int, Guid>>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }
}
