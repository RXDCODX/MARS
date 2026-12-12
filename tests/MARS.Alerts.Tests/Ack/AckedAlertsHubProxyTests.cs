using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Models.Overlay.Ack;
using MARS.Shared.Contracts.Alerts;
using Moq;
using Xunit;

namespace MARS.Alerts.Tests.Ack;

/// <summary>
/// Обёртка типизированного клиента: корреляция и дедлайн проставляются в
/// конверт, а ожидание регистрируется до фактической отправки.
/// </summary>
public class AckedAlertsHubProxyTests
{
    [Fact]
    public async Task WithAckStampsCorrelationAndRegistersExpectation()
    {
        var inner = new Mock<IAlertsHub>();
        inner.Setup(hub => hub.Alert(It.IsAny<AlertEvent>())).Returns(Task.CompletedTask);

        var tracker = new Mock<IAckTracker>();
        tracker
            .Setup(instance => instance.SnapshotPrimaryConnections())
            .Returns(new[] { "primary" });
        tracker
            .Setup(instance =>
                instance.Register(
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<AckPolicy>(),
                    It.IsAny<IReadOnlyCollection<string>>(),
                    It.IsAny<Func<Task>>()
                )
            )
            .Returns(true);

        var correlationId = Guid.NewGuid();
        var policy = new AckPolicy
        {
            Pickup = TimeSpan.FromSeconds(30),
            Playback = TimeSpan.FromSeconds(40),
            MaxAttempts = 2,
            CorrelationId = correlationId,
        };
        var payload = new AlertEvent();

        await inner.Object.WithAck(policy, tracker.Object).Alert(payload);

        Assert.Equal(correlationId, payload.CorrelationId);
        Assert.Equal(40000, payload.AckTimeoutMs);

        tracker.Verify(
            instance =>
                instance.Register(
                    correlationId,
                    nameof(IAlertsHub.Alert),
                    policy,
                    It.Is<IReadOnlyCollection<string>>(connections =>
                        connections.Contains("primary")
                    ),
                    It.IsAny<Func<Task>>()
                ),
            Times.Once
        );

        inner.Verify(hub => hub.Alert(payload), Times.Once);
    }

    [Fact]
    public async Task WithAckDoesNotSendWhenNoPrimaryConnected()
    {
        var inner = new Mock<IAlertsHub>();
        var tracker = new Mock<IAckTracker>();
        tracker
            .Setup(instance => instance.SnapshotPrimaryConnections())
            .Returns(Array.Empty<string>());
        tracker
            .Setup(instance =>
                instance.Register(
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<AckPolicy>(),
                    It.IsAny<IReadOnlyCollection<string>>(),
                    It.IsAny<Func<Task>>()
                )
            )
            .Returns(false);

        await inner
            .Object.WithAck(
                new AckPolicy
                {
                    Pickup = TimeSpan.FromSeconds(1),
                    Playback = TimeSpan.FromSeconds(1),
                },
                tracker.Object
            )
            .Alert(new AlertEvent());

        inner.Verify(hub => hub.Alert(It.IsAny<AlertEvent>()), Times.Never);
    }

    [Fact]
    public void WithAckRejectsMethodWithoutPayload()
    {
        var tracker = new Mock<IAckTracker>();
        var proxy = new Mock<IAlertsHub>().Object.WithAck(
            new AckPolicy { Pickup = TimeSpan.FromSeconds(1), Playback = TimeSpan.FromSeconds(1) },
            tracker.Object
        );

        Assert.Throws<NotSupportedException>(() =>
        {
            _ = proxy.Credits();
        });
    }

    [Fact]
    public void WithAckValidatesPolicy()
    {
        var tracker = new Mock<IAckTracker>();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Mock<IAlertsHub>().Object.WithAck(
                new AckPolicy { Pickup = TimeSpan.Zero, Playback = TimeSpan.FromSeconds(1) },
                tracker.Object
            )
        );

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Mock<IAlertsHub>().Object.WithAck(
                new AckPolicy
                {
                    Pickup = TimeSpan.FromSeconds(1),
                    Playback = TimeSpan.FromSeconds(1),
                    MaxAttempts = 0,
                },
                tracker.Object
            )
        );
    }
}
