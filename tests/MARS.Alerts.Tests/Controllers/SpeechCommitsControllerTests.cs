using MARS.Alerts.Api.Controllers;
using MARS.Alerts.Application.VoiceActivation;
using MARS.Alerts.Tests.EmojiRoulette;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wolverine;

namespace MARS.Alerts.Tests.Controllers;

public class SpeechCommitsControllerTests
{
    private readonly Mock<IVoiceActivationSettingsService> _settings = new();
    private readonly Mock<IMessageBus> _bus = new();
    private readonly ManualTimeProvider _time = new(
        new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)
    );
    private readonly List<object> _published = [];

    public SpeechCommitsControllerTests()
    {
        _bus.Setup(bus => bus.PublishAsync(It.IsAny<object>(), It.IsAny<DeliveryOptions>()))
            .Callback<object, DeliveryOptions?>(
                (message, _) =>
                {
                    if (message is SpeechTranscriptCommittedEvent committed)
                    {
                        _published.Add(committed);
                    }
                }
            )
            .Returns(ValueTask.CompletedTask);
    }

    [Fact]
    public async Task Commit_NotPausedPublishesTrimmedEvent()
    {
        SetupSettings(paused: false);
        var controller = CreateController();

        var result = await controller.Commit(
            new SpeechTranscriptCommitRequest { SessionId = "  tab-1  ", Text = "  аяка привет  " },
            TestContext.Current.CancellationToken
        );

        var accepted = Assert.IsType<StatusCodeResult>(result);
        Assert.Equal(StatusCodes.Status202Accepted, accepted.StatusCode);
        var published = Assert.IsType<SpeechTranscriptCommittedEvent>(Assert.Single(_published));
        Assert.Equal("tab-1", published.SessionId);
        Assert.Equal("аяка привет", published.Text);
        Assert.Equal(_time.GetUtcNow().UtcDateTime, published.CommittedAtUtc);
    }

    [Fact]
    public async Task Commit_PausedAcceptsWithoutPublishing()
    {
        SetupSettings(paused: true);
        var controller = CreateController();

        var result = await controller.Commit(
            new SpeechTranscriptCommitRequest { SessionId = "tab-1", Text = "аяка" },
            TestContext.Current.CancellationToken
        );

        Assert.Equal(
            StatusCodes.Status202Accepted,
            Assert.IsType<StatusCodeResult>(result).StatusCode
        );
        Assert.Empty(_published);
    }

    [Fact]
    public async Task Commit_BlankTextAcceptsWithoutPublishing()
    {
        var controller = CreateController();

        var result = await controller.Commit(
            new SpeechTranscriptCommitRequest { SessionId = "tab-1", Text = "   " },
            TestContext.Current.CancellationToken
        );

        Assert.Equal(
            StatusCodes.Status202Accepted,
            Assert.IsType<StatusCodeResult>(result).StatusCode
        );
        Assert.Empty(_published);
        _settings.Verify(service => service.GetAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(null, "аяка")]
    [InlineData("   ", "аяка")]
    [InlineData("tab-1", null)]
    public async Task Commit_MissingRequiredFieldsReturnsBadRequest(string? sessionId, string? text)
    {
        var controller = CreateController();

        var result = await controller.Commit(
            new SpeechTranscriptCommitRequest { SessionId = sessionId, Text = text },
            TestContext.Current.CancellationToken
        );

        if (text is null)
        {
            Assert.Equal(
                StatusCodes.Status202Accepted,
                Assert.IsType<StatusCodeResult>(result).StatusCode
            );
        }
        else
        {
            Assert.IsType<BadRequestObjectResult>(result);
        }
    }

    [Fact]
    public async Task Commit_TooLongSessionIdReturnsBadRequest()
    {
        var controller = CreateController();

        var result = await controller.Commit(
            new SpeechTranscriptCommitRequest { SessionId = new string('a', 129), Text = "аяка" },
            TestContext.Current.CancellationToken
        );

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Commit_SettingsUnavailableReturnsServiceUnavailable()
    {
        _settings
            .Setup(service => service.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<VoiceActivationSettingsDto>.Fail("db down"));
        var controller = CreateController();

        var result = await controller.Commit(
            new SpeechTranscriptCommitRequest { SessionId = "tab-1", Text = "аяка" },
            TestContext.Current.CancellationToken
        );

        var status = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, status.StatusCode);
        Assert.Empty(_published);
    }

    private void SetupSettings(bool paused) =>
        _settings
            .Setup(service => service.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(
                OperationResult<VoiceActivationSettingsDto>.Ok(
                    new VoiceActivationSettingsDto { IsPaused = paused }
                )
            );

    private SpeechCommitsController CreateController() =>
        new(_settings.Object, _time, NullLogger<SpeechCommitsController>.Instance, _bus.Object);
}
