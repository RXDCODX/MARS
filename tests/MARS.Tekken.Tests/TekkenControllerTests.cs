using MARS.Tekken.Api.Controllers;
using MARS.Tekken.Application.Models;
using MARS.Tekken.Application.Ports;
using MARS.Tekken.Application.Services;
using MARS.Tekken.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Tekken.Tests;

public sealed class TekkenControllerTests
{
    [Fact]
    public async Task EndpointsDelegateToServiceAndReturnOperationResult()
    {
        var ct = TestContext.Current.CancellationToken;
        var repository = new Mock<ITekkenRepository>();
        repository
            .Setup(item => item.GetSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TrackerSettings());
        repository
            .Setup(item => item.GetTargetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((TrackedTarget?)null);
        repository
            .Setup(item =>
                item.SaveSettingsAsync(It.IsAny<TrackerSettings>(), It.IsAny<CancellationToken>())
            )
            .Returns(Task.CompletedTask);
        repository
            .Setup(item => item.ClearTargetAndDataAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var service = new TekkenService(
            repository.Object,
            Mock.Of<ITekkenApiClient>(),
            Mock.Of<ISteamProfileClient>(),
            new TekkenPollSignal(),
            Mock.Of<MARS.Shared.Kernel.Observability.IBusinessActivityLogger>(),
            TimeProvider.System,
            NullLogger<TekkenService>.Instance
        );
        var controller = new TekkenController(service);

        Assert.IsType<OkObjectResult>((await controller.GetStatus(ct)).Result);
        Assert.IsType<OkObjectResult>((await controller.GetOverlay(ct)).Result);
        Assert.IsType<OkObjectResult>(
            (await controller.Preview(new TekkenTargetRequest { TekkenId = "bad" }, ct)).Result
        );
        Assert.IsType<OkObjectResult>(
            (await controller.Confirm(new TekkenTargetRequest { TekkenId = "bad" }, ct)).Result
        );
        Assert.IsType<OkObjectResult>((await controller.DeleteTarget(ct)).Result);
        Assert.IsType<OkObjectResult>(
            (
                await controller.SetSettings(
                    new TekkenPollIntervalRequest { PollIntervalSeconds = 45 },
                    ct
                )
            ).Result
        );
        Assert.IsType<OkObjectResult>((await controller.Refresh(ct)).Result);
    }
}
