using MARS.Alerts.Api.Controllers;
using MARS.Alerts.Application.VoiceActivation;
using MARS.Shared.Kernel;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace MARS.Alerts.Tests.Controllers;

public class VoiceActivationControllerTests
{
    private readonly Mock<IVoiceActivationSettingsService> _settings = new();

    [Fact]
    public async Task GetSettings_ReturnsDto()
    {
        var dto = Dto();
        _settings
            .Setup(service => service.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<VoiceActivationSettingsDto>.Ok(dto));
        var controller = new VoiceActivationController(_settings.Object);

        var result = await controller.GetSettings(TestContext.Current.CancellationToken);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(dto, ok.Value);
    }

    [Fact]
    public async Task UpdateSettings_ValidRequestReturnsUpdatedDto()
    {
        var dto = Dto(global: 10, perAlert: 40, window: 30);
        _settings
            .Setup(service => service.UpdateAsync(10, 40, 30, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<VoiceActivationSettingsDto>.Ok(dto));
        var controller = new VoiceActivationController(_settings.Object);

        var result = await controller.UpdateSettings(
            new VoiceActivationSettingsUpdateRequest
            {
                GlobalCooldownSeconds = 10,
                PerAlertCooldownSeconds = 40,
                TranscriptWindowWords = 30,
            },
            TestContext.Current.CancellationToken
        );

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(dto, ok.Value);
    }

    [Theory]
    [InlineData(-1, 30, 20)]
    [InlineData(3601, 30, 20)]
    [InlineData(5, 3601, 20)]
    [InlineData(5, 30, 4)]
    [InlineData(5, 30, 101)]
    public async Task UpdateSettings_InvalidRequestReturnsBadRequest(
        int global,
        int perAlert,
        int window
    )
    {
        var controller = new VoiceActivationController(_settings.Object);

        var result = await controller.UpdateSettings(
            new VoiceActivationSettingsUpdateRequest
            {
                GlobalCooldownSeconds = global,
                PerAlertCooldownSeconds = perAlert,
                TranscriptWindowWords = window,
            },
            TestContext.Current.CancellationToken
        );

        var bad = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.NotNull(bad.Value);
        _settings.Verify(
            service =>
                service.UpdateAsync(
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<int>(),
                    It.IsAny<CancellationToken>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task GetSettings_FailureDoesNotLeakInternalError()
    {
        _settings
            .Setup(service => service.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                OperationResult<VoiceActivationSettingsDto>.Fail(
                    "Npgsql connection refused: secret"
                )
            );
        var controller = new VoiceActivationController(_settings.Object);

        var result = await controller.GetSettings(TestContext.Current.CancellationToken);

        var status = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, status.StatusCode);
        Assert.DoesNotContain(
            "secret",
            System.Text.Json.JsonSerializer.Serialize(status.Value),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task UpdateSettings_FailureDoesNotLeakInternalError()
    {
        _settings
            .Setup(service => service.UpdateAsync(10, 40, 30, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                OperationResult<VoiceActivationSettingsDto>.Fail(
                    "Npgsql connection refused: secret"
                )
            );
        var controller = new VoiceActivationController(_settings.Object);

        var result = await controller.UpdateSettings(
            new VoiceActivationSettingsUpdateRequest
            {
                GlobalCooldownSeconds = 10,
                PerAlertCooldownSeconds = 40,
                TranscriptWindowWords = 30,
            },
            TestContext.Current.CancellationToken
        );

        var status = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, status.StatusCode);
        Assert.DoesNotContain(
            "secret",
            System.Text.Json.JsonSerializer.Serialize(status.Value),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task SetPaused_FailureDoesNotLeakInternalError()
    {
        _settings
            .Setup(service => service.SetPausedAsync(true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                OperationResult<VoiceActivationSettingsDto>.Fail(
                    "Npgsql connection refused: secret"
                )
            );
        var controller = new VoiceActivationController(_settings.Object);

        var result = await controller.SetPaused(
            new VoiceActivationPauseRequest { Paused = true },
            TestContext.Current.CancellationToken
        );

        var status = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, status.StatusCode);
        Assert.DoesNotContain(
            "secret",
            System.Text.Json.JsonSerializer.Serialize(status.Value),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task SetPaused_ReturnsFullSettings()
    {
        var dto = Dto(paused: true);
        _settings
            .Setup(service => service.SetPausedAsync(true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<VoiceActivationSettingsDto>.Ok(dto));
        var controller = new VoiceActivationController(_settings.Object);

        var result = await controller.SetPaused(
            new VoiceActivationPauseRequest { Paused = true },
            TestContext.Current.CancellationToken
        );

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(dto, ok.Value);
    }

    private static VoiceActivationSettingsDto Dto(
        int global = 5,
        int perAlert = 30,
        int window = 20,
        bool paused = false
    ) =>
        new()
        {
            GlobalCooldownSeconds = global,
            PerAlertCooldownSeconds = perAlert,
            TranscriptWindowWords = window,
            IsPaused = paused,
        };
}
