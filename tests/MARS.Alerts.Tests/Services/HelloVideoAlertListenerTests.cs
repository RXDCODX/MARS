using MARS.Alerts.Application.TwitchRewards.Listeners;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Models.Overlay.Ack;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.MediaStorage.Models;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using MARS.Twitch.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace MARS.Alerts.Tests.Services;

/// <summary>
/// Запрос hello-video превращается в алерт с корреляцией и дедлайном,
/// посчитанным из длительности медиа.
/// </summary>
public class HelloVideoAlertListenerTests
{
    private readonly Mock<IAlertsHub> _clients = new();
    private readonly Mock<IHubClients<IAlertsHub>> _hubClients = new();
    private readonly Mock<IHubContext<AlertsHub, IAlertsHub>> _hubContext = new();
    private readonly Mock<IAckTracker> _tracker = new();

    public HelloVideoAlertListenerTests()
    {
        _hubClients.Setup(clients => clients.All).Returns(_clients.Object);
        _hubContext.SetupGet(context => context.Clients).Returns(_hubClients.Object);

        _tracker
            .Setup(tracker => tracker.SnapshotPrimaryConnections())
            .Returns(new[] { "primary" });
    }

    [Fact]
    public async Task Handle_SendsAlertWithCorrelationAndDurationBasedDeadline()
    {
        AckPolicy? capturedPolicy = null;
        AlertEvent? sent = null;

        _tracker
            .Setup(tracker =>
                tracker.Register(
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<AckPolicy>(),
                    It.IsAny<IReadOnlyCollection<string>>(),
                    It.IsAny<Func<Task>>()
                )
            )
            .Callback<Guid, string, AckPolicy, IReadOnlyCollection<string>, Func<Task>>(
                (_, _, policy, _, _) => capturedPolicy = policy
            )
            .Returns(true);

        _clients
            .Setup(clients => clients.Alert(It.IsAny<AlertEvent>()))
            .Callback<AlertEvent>(alert => sent = alert)
            .Returns(Task.CompletedTask);

        var attemptId = Guid.NewGuid();

        await Listener()
            .Handle(
                new HelloVideoAlertRequestedEvent
                {
                    AttemptId = attemptId,
                    TwitchId = "1",
                    DisplayName = "Pyro",
                    Message = "привет",
                    MediaInfoId = Guid.NewGuid(),
                    Media = Media(durationSeconds: 30),
                    User = new TwitchUserDto
                    {
                        TwitchId = "1",
                        UserLogin = "pyro",
                        DisplayName = "Pyro",
                        ChatColor = "#FF0000",
                    },
                },
                TestContext.Current.CancellationToken
            );

        Assert.NotNull(capturedPolicy);
        Assert.Equal(TimeSpan.FromSeconds(30), capturedPolicy!.Pickup);
        Assert.Equal(TimeSpan.FromSeconds(38), capturedPolicy.Playback);
        Assert.Equal(2, capturedPolicy.MaxAttempts);
        Assert.Equal(attemptId, capturedPolicy.CorrelationId);

        Assert.NotNull(sent);
        Assert.Equal(attemptId, sent!.CorrelationId);
        Assert.True(sent.Media.HasValue);
        Assert.Equal("Pyro привет", sent.Media!.Value.MediaInfo.TextInfo.Text);
    }

    [Fact]
    public async Task Handle_ReportsFailureWhenMediaIsMissing()
    {
        var attemptId = Guid.NewGuid();

        await Listener()
            .Handle(
                new HelloVideoAlertRequestedEvent
                {
                    AttemptId = attemptId,
                    TwitchId = "1",
                    DisplayName = "Pyro",
                    Message = string.Empty,
                },
                TestContext.Current.CancellationToken
            );

        _tracker.Verify(tracker => tracker.Fail(attemptId, "Alert", "media-missing"), Times.Once);
        _clients.Verify(clients => clients.Alert(It.IsAny<AlertEvent>()), Times.Never);
    }

    [Fact]
    public async Task Handle_SkipsRequestWithoutAttemptId()
    {
        await Listener()
            .Handle(
                new HelloVideoAlertRequestedEvent
                {
                    TwitchId = "1",
                    DisplayName = "Pyro",
                    Message = string.Empty,
                    Media = Media(7),
                },
                TestContext.Current.CancellationToken
            );

        _clients.Verify(clients => clients.Alert(It.IsAny<AlertEvent>()), Times.Never);
        _tracker.Verify(
            tracker => tracker.Fail(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>()),
            Times.Never
        );
    }

    private HelloVideoAlertListener Listener() =>
        new(_hubContext.Object, _tracker.Object, NullLogger<HelloVideoAlertListener>.Instance);

    private static MediaInfo Media(int durationSeconds) =>
        new()
        {
            TextInfo = new MediaTextInfo { Text = "{user.name} привет" },
            FileInfo = new MediaFileInfo
            {
                Type = MediaType.Video,
                FilePath = "/HelloVideos/hello.mp4",
                FileName = "hello.mp4",
                Extension = ".mp4",
            },
            PositionInfo = new MediaPositionInfo(),
            MetaInfo = new MediaMetaInfo { Duration = durationSeconds, DisplayName = "hello" },
            StylesInfo = new MediaStylesInfo(),
        };
}
