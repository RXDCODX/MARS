using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MARS.Alerts.Api.Controllers;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.MediaStorage.Models;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Kernel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace MARS.Alerts.Tests.Controllers;

public class MediaAlertsControllerTests
{
    private readonly Mock<IAlertsHub> _clients = new();
    private readonly Mock<IHubClients<IAlertsHub>> _hubClients = new();
    private readonly Mock<IHubContext<AlertsHub, IAlertsHub>> _hubContext = new();
    private readonly List<AlertEvent> _sent = [];

    public MediaAlertsControllerTests()
    {
        _clients
            .Setup(c => c.Alert(It.IsAny<AlertEvent>()))
            .Callback<AlertEvent>(alert => _sent.Add(alert))
            .Returns(Task.CompletedTask);
        _hubClients.Setup(c => c.All).Returns(_clients.Object);
        _hubContext.Setup(h => h.Clients).Returns(_hubClients.Object);
    }

    [Fact]
    public async Task Post_ValidMedia_SendsAlertWithMedia()
    {
        var controller = CreateController();
        var media = CreateMedia("/Alerts/uploaded_mems/alert.png");

        var result = await controller.Post(media, TestContext.Current.CancellationToken);

        var op = Assert.IsType<OkObjectResult>(result.Result).Value as OperationResult;
        Assert.NotNull(op);
        Assert.True(op!.Success, op.ErrorMessage);
        var sent = Assert.Single(_sent);
        Assert.NotNull(sent.Media);
        Assert.Equal(media.Id, sent.Media!.Value.MediaInfo.Id);
        Assert.Equal(media.FileInfo.FilePath, sent.Media.Value.MediaInfo.FileInfo.FilePath);
        _clients.Verify(c => c.Alert(It.IsAny<AlertEvent>()), Times.Once);
    }

    [Fact]
    public async Task Post_NullMedia_ReturnsFailAndSendsNothing()
    {
        var controller = CreateController();

        var result = await controller.Post(null, TestContext.Current.CancellationToken);

        var op = Assert.IsType<OkObjectResult>(result.Result).Value as OperationResult;
        Assert.NotNull(op);
        Assert.False(op!.Success);
        Assert.Equal("Медиа не передано", op.ErrorMessage);
        Assert.Empty(_sent);
        _clients.Verify(c => c.Alert(It.IsAny<AlertEvent>()), Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Post_EmptyFilePath_ReturnsFailAndSendsNothing(string filePath)
    {
        var controller = CreateController();
        var media = CreateMedia(filePath);

        var result = await controller.Post(media, TestContext.Current.CancellationToken);

        var op = Assert.IsType<OkObjectResult>(result.Result).Value as OperationResult;
        Assert.NotNull(op);
        Assert.False(op!.Success);
        Assert.Equal("У медиа не указан путь к файлу", op.ErrorMessage);
        Assert.Empty(_sent);
        _clients.Verify(c => c.Alert(It.IsAny<AlertEvent>()), Times.Never);
    }

    [Fact]
    public async Task Post_NullFileInfo_ReturnsFailAndSendsNothing()
    {
        var controller = CreateController();
        var media = new MediaInfo
        {
            Id = Guid.NewGuid(),
            TextInfo = new MediaTextInfo(),
            FileInfo = null!,
            PositionInfo = new MediaPositionInfo(),
            MetaInfo = new MediaMetaInfo { DisplayName = "MediaAlert" },
            StylesInfo = new MediaStylesInfo(),
        };

        var result = await controller.Post(media, TestContext.Current.CancellationToken);

        var op = Assert.IsType<OkObjectResult>(result.Result).Value as OperationResult;
        Assert.NotNull(op);
        Assert.False(op!.Success);
        Assert.Equal("У медиа не указан путь к файлу", op.ErrorMessage);
        Assert.Empty(_sent);
        _clients.Verify(c => c.Alert(It.IsAny<AlertEvent>()), Times.Never);
    }

    [Fact]
    public async Task Post_HubThrowsUnexpectedException_ReturnsFailAndLogsError()
    {
        var logger = new Mock<ILogger<MediaAlertsController>>();
        _clients
            .Setup(c => c.Alert(It.IsAny<AlertEvent>()))
            .ThrowsAsync(new InvalidOperationException("hub failed"));
        var controller = CreateController(logger.Object);
        var media = CreateMedia("/Alerts/uploaded_mems/alert.png");

        var result = await controller.Post(media, TestContext.Current.CancellationToken);

        var op = Assert.IsType<OkObjectResult>(result.Result).Value as OperationResult;
        Assert.NotNull(op);
        Assert.False(op!.Success);
        Assert.Equal("Не удалось отправить алерт в оверлей", op.ErrorMessage);
        Assert.Empty(_sent);
        logger.Verify(
            x =>
                x.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => true),
                    It.IsAny<InvalidOperationException>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task Post_HubThrowsOperationCanceled_WhenTokenCanceled_Rethrows()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        _clients
            .Setup(c => c.Alert(It.IsAny<AlertEvent>()))
            .ThrowsAsync(new OperationCanceledException(cts.Token));
        var controller = CreateController();
        var media = CreateMedia("/Alerts/uploaded_mems/alert.png");

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            controller.Post(media, cts.Token)
        );
        Assert.Empty(_sent);
    }

    private MediaAlertsController CreateController(ILogger<MediaAlertsController>? logger = null)
    {
        return new MediaAlertsController(
            _hubContext.Object,
            logger ?? NullLogger<MediaAlertsController>.Instance
        );
    }

    private static MediaInfo CreateMedia(string filePath)
    {
        return new MediaInfo
        {
            Id = Guid.NewGuid(),
            TextInfo = new MediaTextInfo(),
            FileInfo = new MediaFileInfo
            {
                Type = MediaType.Image,
                FilePath = filePath,
                FileName = "alert.png",
                Extension = ".png",
            },
            PositionInfo = new MediaPositionInfo(),
            MetaInfo = new MediaMetaInfo { DisplayName = "MediaAlert" },
            StylesInfo = new MediaStylesInfo(),
        };
    }
}
