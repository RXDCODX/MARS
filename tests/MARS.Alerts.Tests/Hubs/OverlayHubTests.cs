using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MARS.Alerts.Infrastructure.Audio;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Models.Overlay.Ack;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.Modules.Alerts.Application.Adhd;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.SoundRequest;
using MARS.Platform.Infrastructure.Grpc.Tts;
using MARS.Platform.Infrastructure.Http;
using MARS.Shared.Constants.Alerts;
using MARS.Shared.Contracts;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Models;
using MARS.Shared.Contracts.Twitch.Rest;
using MARS.Shared.Kernel;
using MARS.WaifuGacha.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace MARS.Alerts.Tests.Hubs;

/// <summary>
/// Хаб оверлея — единственная точка входа для браузера: методы <c>MuteAll</c> и
/// <c>UnmuteSessions</c> проксируют в <see cref="SoundMuteCoordinator"/>, а
/// <c>UpdateAdhdConfig</c>/<c>OnConnectedAsync</c> читают и пишут раскладку
/// ADHD-экрана через <see cref="IAdhdLayoutService"/>.
/// </summary>
/// <remarks>
/// Рассылка идёт через <see cref="IHubContext{THub,T}"/>, поэтому получатели
/// видны здесь: <c>Clients</c> самого хаба в юнит-тесте недоступен.
/// </remarks>
public class OverlayHubTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly Mock<IMarsGrpcClient> _grpc = new();
    private readonly Mock<IAudioControllerClient> _audio = new();
    private readonly Mock<ITtsApi> _tts = new();
    private readonly Mock<ISoundRequestApi> _soundRequest = new();
    private readonly Mock<IAdhdLayoutService> _adhdLayout = new();
    private readonly Mock<IAlertsHub> _clients = new();
    private readonly Mock<IHubClients<IAlertsHub>> _hubClients = new();
    private readonly Mock<IAckTracker> _ackTracker = new();

    public OverlayHubTests()
    {
        _grpc.SetupGet(client => client.Tts).Returns(_tts.Object);
        _grpc.SetupGet(client => client.SoundRequest).Returns(_soundRequest.Object);

        _tts.Setup(client =>
                client.SetMuteStateAsync(
                    It.IsAny<bool>(),
                    It.IsAny<double>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .Returns(Task.CompletedTask);

        _soundRequest
            .Setup(client => client.MuteAllAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _soundRequest
            .Setup(client => client.UnmuteAllAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _hubClients
            .Setup(clients => clients.AllExcept(It.IsAny<IReadOnlyList<string>>()))
            .Returns(_clients.Object);
        _hubClients.Setup(clients => clients.Client(It.IsAny<string>())).Returns(_clients.Object);
        _clients
            .Setup(client => client.AdhdConfig(It.IsAny<AdhdConfigEvent>()))
            .Returns(Task.CompletedTask);
    }

    [Fact]
    public async Task MuteAll_RelaysExcludedProcessesToCoordinator()
    {
        var hub = CreateHub();

        await hub.MuteAll(new[] { "obs64", "obs-browser" });

        _audio.Verify(
            client =>
                client.MuteAsync(
                    It.Is<IReadOnlyList<string>>(names =>
                        names.SequenceEqual(new[] { "obs64", "obs-browser" })
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
        _soundRequest.Verify(
            client => client.MuteAllAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );
        _tts.Verify(
            client =>
                client.SetMuteStateAsync(true, It.IsAny<double>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    [Fact]
    public async Task UnmuteSessions_RelaysToCoordinator()
    {
        var hub = CreateHub();

        await hub.UnmuteSessions();

        _audio.Verify(client => client.UnmuteAsync(It.IsAny<CancellationToken>()), Times.Once);
        _soundRequest.Verify(
            client => client.UnmuteAllAsync(It.IsAny<CancellationToken>()),
            Times.Once
        );
        _tts.Verify(
            client =>
                client.SetMuteStateAsync(false, It.IsAny<double>(), It.IsAny<CancellationToken>()),
            Times.Once
        );
    }

    /// <summary>
    /// Сохранённая раскладка уходит остальным оверлеям, а не только автору:
    /// открытая в другой вкладке панель должна перерисоваться без перезагрузки.
    /// </summary>
    [Fact]
    public async Task UpdateAdhdConfig_WritesAndNotifiesOtherOverlays()
    {
        var config = new MARS.Shared.Contracts.Models.AdhdLayoutConfigDto
        {
            ShowRainEffect = false,
            DvdLogosCount = 5,
        };
        AdhdConfigEvent? sent = null;

        _adhdLayout
            .Setup(service => service.UpdateAsync(config, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                OperationResult<MARS.Shared.Contracts.Models.AdhdLayoutConfigDto>.Ok(config)
            );
        _clients
            .Setup(client => client.AdhdConfig(It.IsAny<AdhdConfigEvent>()))
            .Callback<AdhdConfigEvent>(payload => sent = payload)
            .Returns(Task.CompletedTask);

        var saved = await CreateHub().UpdateAdhdConfig(config);

        Assert.True(saved);
        Assert.NotNull(sent);
        _hubClients.Verify(
            clients =>
                clients.AllExcept(
                    It.Is<IReadOnlyList<string>>(ids => ids.Contains("connection-1"))
                ),
            Times.Once
        );

        var received = sent!.Config;

        Assert.NotNull(received);
        Assert.False(received!.ShowRainEffect);
        Assert.Equal(5, received.DvdLogosCount);
    }

    /// <summary>
    /// Отказ записи — это <see langword="false"/>, а не исключение: панель уже
    /// перерисована из локального состояния и должна узнать, что сохранять было
    /// некуда, но не сломаться от этого.
    /// </summary>
    [Fact]
    public async Task UpdateAdhdConfig_ReturnsFalseWhenWriteFails()
    {
        _adhdLayout
            .Setup(service =>
                service.UpdateAsync(
                    It.IsAny<MARS.Shared.Contracts.Models.AdhdLayoutConfigDto>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                OperationResult<MARS.Shared.Contracts.Models.AdhdLayoutConfigDto>.Fail(
                    "база недоступна",
                    HttpStatusCode.ServiceUnavailable
                )
            );

        var saved = await CreateHub()
            .UpdateAdhdConfig(new MARS.Shared.Contracts.Models.AdhdLayoutConfigDto());

        Assert.False(saved);
        _clients.Verify(client => client.AdhdConfig(It.IsAny<AdhdConfigEvent>()), Times.Never);
    }

    /// <summary>
    /// Подключившаяся вкладка сразу получает сохранённую раскладку: иначе
    /// страница показывает набор виджетов по умолчанию, пока кто-нибудь не
    /// поменяет настройку, и сохранённое выглядит потерянным.
    /// </summary>
    [Fact]
    public async Task OnConnectedAsync_SendsStoredConfigToCaller()
    {
        var config = new MARS.Shared.Contracts.Models.AdhdLayoutConfigDto { ShowQuiz = false };
        AdhdConfigEvent? sent = null;

        _adhdLayout
            .Setup(service => service.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                OperationResult<MARS.Shared.Contracts.Models.AdhdLayoutConfigDto>.Ok(config)
            );
        _clients
            .Setup(client => client.AdhdConfig(It.IsAny<AdhdConfigEvent>()))
            .Callback<AdhdConfigEvent>(payload => sent = payload)
            .Returns(Task.CompletedTask);

        await CreateHub().OnConnectedAsync();

        _hubClients.Verify(clients => clients.Client("connection-1"), Times.Once);
        Assert.NotNull(sent);

        var received = sent!.Config;

        Assert.NotNull(received);
        Assert.False(received!.ShowQuiz);
    }

    /// <summary>
    /// Ошибка чтения не роняет подключение: оверлей без раскладки работает на
    /// значениях по умолчанию, а разрыв соединения был бы хуже.
    /// </summary>
    [Fact]
    public async Task OnConnectedAsync_KeepsConnectionWhenReadFails()
    {
        _adhdLayout
            .Setup(service => service.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                OperationResult<MARS.Shared.Contracts.Models.AdhdLayoutConfigDto>.Fail(
                    "база недоступна",
                    HttpStatusCode.ServiceUnavailable
                )
            );

        await CreateHub().OnConnectedAsync();

        _clients.Verify(client => client.AdhdConfig(It.IsAny<AdhdConfigEvent>()), Times.Never);
    }

    /// <summary>
    /// Оверлей из OBS открывается с <c>?overlayRole=primary</c>: только его
    /// подтверждение считается показом в эфире.
    /// </summary>
    [Fact]
    public async Task OnConnectedAsync_RegistersPrimaryOverlayFromQuery()
    {
        await CreateHub("?overlayRole=primary").OnConnectedAsync();

        _ackTracker.Verify(
            tracker => tracker.RegisterPrimaryConnection("connection-1"),
            Times.Once
        );
    }

    [Fact]
    public async Task OnConnectedAsync_DoesNotRegisterOverlayWithoutRole()
    {
        await CreateHub().OnConnectedAsync();

        _ackTracker.Verify(
            tracker => tracker.RegisterPrimaryConnection(It.IsAny<string>()),
            Times.Never
        );
    }

    [Fact]
    public async Task ReportAlertPlayback_RelaysAllStagesFromPrimary()
    {
        var correlationId = Guid.NewGuid();
        _ackTracker.Setup(tracker => tracker.IsPrimaryConnection("connection-1")).Returns(true);
        var hub = CreateHub();

        await hub.ReportAlertPlayback(correlationId, "Alert", AlertPlaybackStage.Started);
        await hub.ReportAlertPlayback(correlationId, "Alert", AlertPlaybackStage.Played);
        await hub.ReportAlertPlayback(correlationId, "Alert", AlertPlaybackStage.Failed, "boom");

        _ackTracker.Verify(tracker => tracker.Started(correlationId, "connection-1"), Times.Once);
        _ackTracker.Verify(
            tracker => tracker.Completed(correlationId, "connection-1", true, null),
            Times.Once
        );
        _ackTracker.Verify(
            tracker => tracker.Completed(correlationId, "connection-1", false, "boom"),
            Times.Once
        );
    }

    [Fact]
    public async Task ReportAlertPlayback_IgnoresNonPrimaryConnection()
    {
        _ackTracker
            .Setup(tracker => tracker.IsPrimaryConnection(It.IsAny<string>()))
            .Returns(false);

        await CreateHub().ReportAlertPlayback(Guid.NewGuid(), "Alert", AlertPlaybackStage.Played);

        _ackTracker.Verify(
            tracker =>
                tracker.Completed(
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<string?>()
                ),
            Times.Never
        );
    }

    private AlertsHub CreateHub(string? queryString = null)
    {
        var context = new Mock<HubCallerContext>();
        context.SetupGet(caller => caller.ConnectionId).Returns("connection-1");
        context
            .SetupGet(caller => caller.ConnectionAborted)
            .Returns(TestContext.Current.CancellationToken);

        if (queryString is not null)
        {
            var httpContext = new DefaultHttpContext();
            httpContext.Request.QueryString = new QueryString(queryString);

            var features = new FeatureCollection();
            features.Set<IHttpContextFeature>(
                new TestHttpContextFeature { HttpContext = httpContext }
            );
            context.SetupGet(caller => caller.Features).Returns(features);
        }

        var hubContext = new Mock<IHubContext<AlertsHub, IAlertsHub>>();
        hubContext.SetupGet(context => context.Clients).Returns(_hubClients.Object);

        return new AlertsHub(
            CreateCoordinator(),
            _adhdLayout.Object,
            hubContext.Object,
            _grpc.Object,
            _ackTracker.Object,
            NullLogger<AlertsHub>.Instance
        )
        {
            Context = context.Object,
        };
    }

    private sealed class TestHttpContextFeature : IHttpContextFeature
    {
        public HttpContext? HttpContext { get; set; }
    }

    private SoundMuteCoordinator CreateCoordinator() =>
        new(_audio.Object, _grpc.Object, NullLogger<SoundMuteCoordinator>.Instance);
}
