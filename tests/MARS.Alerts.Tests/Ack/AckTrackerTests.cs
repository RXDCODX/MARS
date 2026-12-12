using System.Collections.Concurrent;
using MARS.Alerts.Models.Overlay.Ack;
using MARS.Alerts.Presentation.Overlay.Ack;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wolverine;
using Xunit;

namespace MARS.Alerts.Tests.Ack;

/// <summary>
/// Реестр ожиданий оверлея: pickup, playback, повторы и designated-подключения.
/// Время управляется вручную, поэтому тесты не спят реальные таймауты.
/// </summary>
public class AckTrackerTests
{
    private readonly ConcurrentQueue<OverlayPlaybackReportedEvent> _published = new();
    private readonly ManualTimeProvider _time = new();
    private readonly Mock<IBusinessActivityLogger> _activity = new();

    [Fact]
    public async Task RegisterWithoutPrimaryPublishesNoPrimaryFailure()
    {
        var redeliverCount = 0;
        var tracker = CreateTracker();
        var correlationId = Guid.NewGuid();

        var registered = tracker.Register(
            correlationId,
            "Alert",
            Policy(),
            Array.Empty<string>(),
            () =>
            {
                redeliverCount++;
                return Task.CompletedTask;
            }
        );

        Assert.False(registered);
        Assert.Equal(0, redeliverCount);

        var outcome = await WaitForOutcomeAsync();
        Assert.Equal(correlationId, outcome.CorrelationId);
        Assert.False(outcome.Success);
        Assert.Equal("no-primary", outcome.Error);
        Assert.Equal(0, outcome.Attempts);
    }

    [Fact]
    public async Task SuccessFromPrimaryPublishesOutcome()
    {
        var tracker = CreateTracker();
        tracker.RegisterPrimaryConnection("primary");
        var correlationId = Guid.NewGuid();

        Assert.True(
            tracker.Register(
                correlationId,
                "Alert",
                Policy(),
                tracker.SnapshotPrimaryConnections(),
                () => Task.CompletedTask
            )
        );

        tracker.Started(correlationId, "primary");
        tracker.Completed(correlationId, "primary", true, null);

        var outcome = await WaitForOutcomeAsync();
        Assert.True(outcome.Success);
        Assert.Equal(1, outcome.Attempts);
        Assert.Equal("Alert", outcome.EventName);
    }

    [Fact]
    public async Task AckFromNonPrimaryIsIgnored()
    {
        var tracker = CreateTracker();
        tracker.RegisterPrimaryConnection("primary");
        var correlationId = Guid.NewGuid();
        tracker.Register(
            correlationId,
            "Alert",
            Policy(),
            tracker.SnapshotPrimaryConnections(),
            () => Task.CompletedTask
        );

        tracker.Started(correlationId, "second-window");
        tracker.Completed(correlationId, "second-window", true, null);

        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Empty(_published);
    }

    [Fact]
    public async Task PlaybackTimeoutRetriesThenPublishesFailure()
    {
        var redeliverCount = 0;
        var tracker = CreateTracker();
        tracker.RegisterPrimaryConnection("primary");
        var correlationId = Guid.NewGuid();

        tracker.Register(
            correlationId,
            "Alert",
            Policy(maxAttempts: 2),
            tracker.SnapshotPrimaryConnections(),
            () =>
            {
                redeliverCount++;
                return Task.CompletedTask;
            }
        );

        tracker.Started(correlationId, "primary");
        _time.FireAll();

        Assert.Equal(1, redeliverCount);

        _time.FireAll();

        var outcome = await WaitForOutcomeAsync();
        Assert.False(outcome.Success);
        Assert.Equal(2, outcome.Attempts);
        Assert.Equal("pickup-timeout", outcome.Error);
    }

    [Fact]
    public async Task FailedAckRetriesWithTheSameCorrelation()
    {
        var redeliverCount = 0;
        var tracker = CreateTracker();
        tracker.RegisterPrimaryConnection("primary");
        var correlationId = Guid.NewGuid();

        tracker.Register(
            correlationId,
            "Alert",
            Policy(maxAttempts: 2),
            tracker.SnapshotPrimaryConnections(),
            () =>
            {
                redeliverCount++;
                return Task.CompletedTask;
            }
        );

        tracker.Started(correlationId, "primary");
        tracker.Completed(correlationId, "primary", false, "decode-error");

        Assert.Equal(1, redeliverCount);

        tracker.Completed(correlationId, "primary", false, "decode-error");

        var outcome = await WaitForOutcomeAsync();
        Assert.False(outcome.Success);
        Assert.Equal("decode-error", outcome.Error);
        Assert.Equal(2, outcome.Attempts);
    }

    [Fact]
    public async Task DisconnectedPrimaryFailsPendingAttempts()
    {
        var tracker = CreateTracker();
        tracker.RegisterPrimaryConnection("primary");
        var correlationId = Guid.NewGuid();
        tracker.Register(
            correlationId,
            "Alert",
            Policy(maxAttempts: 1),
            tracker.SnapshotPrimaryConnections(),
            () => Task.CompletedTask
        );

        tracker.UnregisterPrimaryConnection("primary");
        tracker.AbortConnection("primary", "primary-disconnected");

        var outcome = await WaitForOutcomeAsync();
        Assert.False(outcome.Success);
        Assert.Equal("primary-disconnected", outcome.Error);
    }

    private AckTracker CreateTracker()
    {
        var bus = new Mock<IMessageBus>();
        bus.Setup(publisher =>
                publisher.PublishAsync(
                    It.IsAny<OverlayPlaybackReportedEvent>(),
                    It.IsAny<DeliveryOptions>()
                )
            )
            .Callback<OverlayPlaybackReportedEvent, DeliveryOptions>(
                (message, _) => _published.Enqueue(message)
            );

        var provider = new ServiceCollection().AddSingleton(bus.Object).BuildServiceProvider();

        return new AckTracker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            _activity.Object,
            _time,
            NullLogger<AckTracker>.Instance
        );
    }

    private static AckPolicy Policy(int maxAttempts = 1) =>
        new()
        {
            Pickup = TimeSpan.FromSeconds(30),
            Playback = TimeSpan.FromSeconds(40),
            MaxAttempts = maxAttempts,
        };

    private async Task<OverlayPlaybackReportedEvent> WaitForOutcomeAsync()
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if (_published.TryDequeue(out var outcome))
            {
                return outcome;
            }

            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("Итог проигрывания не опубликован");
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private readonly List<ManualTimer> _timers = new();

        public override ITimer CreateTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period
        )
        {
            var timer = new ManualTimer(callback, state);

            lock (_timers)
            {
                _timers.Add(timer);
            }

            return timer;
        }

        public void FireAll()
        {
            ManualTimer[] snapshot;

            lock (_timers)
            {
                snapshot = _timers.ToArray();
            }

            foreach (var timer in snapshot)
            {
                timer.Fire();
            }
        }
    }

    private sealed class ManualTimer(TimerCallback callback, object? state) : ITimer
    {
        public bool Disposed { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose() => Disposed = true;

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }

        public void Fire()
        {
            if (!Disposed)
            {
                callback(state);
            }
        }
    }
}
