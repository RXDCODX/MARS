using MARS.MediaStorage.Api.Rest.Controllers;
using MARS.MediaStorage.Application.Alerts;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.MediaStorage.Tests.Controllers;

public class MediaInfoApiControllerCancellationTests
{
    [Fact]
    public async Task GetAlertFile_RethrowsCancellationWithoutSwallowingIt()
    {
        var alertId = Guid.NewGuid();
        var alerts = new Mock<IAlertService>();
        alerts
            .Setup(service => service.GetFileAsync(alertId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());
        var controller = new MediaInfoApiController(
            alerts.Object,
            NullLogger<MediaInfoApiController>.Instance
        );
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            controller.GetAlertFile(alertId, cts.Token)
        );
    }
}
