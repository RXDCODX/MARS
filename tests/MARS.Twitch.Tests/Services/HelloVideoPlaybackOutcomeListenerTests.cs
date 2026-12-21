using MARS.Shared.Constants.Twitch;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Services.HelloVideos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Применение подтверждения проигрывания к строке зрителя.
///
/// Успех — единственное, что двигает дневную отметку. Провал копит счётчик и
/// включает экспоненциальную паузу, чтобы сломанный оверлей не запускал показ на
/// каждое сообщение зрителя.
/// </summary>
public class HelloVideoPlaybackOutcomeListenerTests
{
    private readonly TwitchTestDbContextFactory _factory = new();
    private readonly Mock<IBusinessActivityLogger> _activity = new();

    [Fact]
    public async Task SuccessMovesLastTimeNotifAndResetsCounters()
    {
        var correlationId = Guid.NewGuid();
        await SeedAsync(
            correlationId,
            LastTimeNotif: DateTime.UtcNow.AddDays(-3),
            consecutiveFailures: 2,
            cooldownUntil: DateTime.UtcNow.AddMinutes(10)
        );

        await Listener()
            .Handle(Report(correlationId, success: true), TestContext.Current.CancellationToken);

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var user = await db.HelloVideosUsers.SingleAsync(
            e => e.TwitchId == "123456789",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HelloVideoAttemptStatus.Played, user.LastAttemptStatus);
        Assert.Equal(0, user.ConsecutiveFailures);
        Assert.Null(user.CooldownUntil);
        Assert.Null(user.LastAttemptCorrelationId);
        Assert.True(user.LastTimeNotif > DateTime.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public async Task FirstFailureStartsTenMinuteCooldown()
    {
        var correlationId = Guid.NewGuid();
        await SeedAsync(correlationId);

        await Listener()
            .Handle(
                Report(correlationId, success: false, error: "playback-timeout"),
                TestContext.Current.CancellationToken
            );

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var user = await db.HelloVideosUsers.SingleAsync(
            e => e.TwitchId == "123456789",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HelloVideoAttemptStatus.Failed, user.LastAttemptStatus);
        Assert.Equal("playback-timeout", user.LastAttemptError);
        Assert.Equal(1, user.ConsecutiveFailures);
        Assert.NotNull(user.CooldownUntil);
        Assert.InRange(
            user.CooldownUntil!.Value,
            DateTime.UtcNow.AddMinutes(9),
            DateTime.UtcNow.AddMinutes(11)
        );
    }

    [Fact]
    public async Task ConsecutiveFailuresDoubleTheCooldown()
    {
        var correlationId = Guid.NewGuid();
        await SeedAsync(correlationId, consecutiveFailures: 2);

        await Listener()
            .Handle(
                Report(correlationId, success: false, error: "playback-timeout"),
                TestContext.Current.CancellationToken
            );

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var user = await db.HelloVideosUsers.SingleAsync(
            e => e.TwitchId == "123456789",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(3, user.ConsecutiveFailures);
        Assert.InRange(
            user.CooldownUntil!.Value,
            DateTime.UtcNow.AddMinutes(39),
            DateTime.UtcNow.AddMinutes(41)
        );
    }

    [Fact]
    public async Task CooldownIsCappedAtSixHours()
    {
        var correlationId = Guid.NewGuid();
        await SeedAsync(correlationId, consecutiveFailures: 12);

        await Listener()
            .Handle(Report(correlationId, success: false), TestContext.Current.CancellationToken);

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var user = await db.HelloVideosUsers.SingleAsync(
            e => e.TwitchId == "123456789",
            TestContext.Current.CancellationToken
        );

        Assert.InRange(
            user.CooldownUntil!.Value,
            DateTime.UtcNow.AddHours(5).AddMinutes(59),
            DateTime.UtcNow.AddHours(6).AddMinutes(1)
        );
    }

    [Fact]
    public async Task UnknownCorrelationIsIgnored()
    {
        await SeedAsync(Guid.NewGuid());

        await Listener()
            .Handle(Report(Guid.NewGuid(), success: true), TestContext.Current.CancellationToken);

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var user = await db.HelloVideosUsers.SingleAsync(
            e => e.TwitchId == "123456789",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HelloVideoAttemptStatus.Pending, user.LastAttemptStatus);
        Assert.True(user.LastTimeNotif < DateTime.UtcNow.AddDays(-1));
    }

    /// <summary>
    /// Sweep закрывает зависшую попытку, но оставляет корреляцию: поздний
    /// успешный итог должен всё-таки засчитать показ.
    /// </summary>
    [Fact]
    public async Task LateSuccessAfterSweepStillMovesLastTimeNotif()
    {
        var correlationId = Guid.NewGuid();
        await SeedAsync(
            correlationId,
            lastAttemptStatus: HelloVideoAttemptStatus.Failed,
            consecutiveFailures: 1,
            cooldownUntil: DateTime.UtcNow.AddMinutes(5)
        );

        await Listener()
            .Handle(Report(correlationId, success: true), TestContext.Current.CancellationToken);

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var user = await db.HelloVideosUsers.SingleAsync(
            e => e.TwitchId == "123456789",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(HelloVideoAttemptStatus.Played, user.LastAttemptStatus);
        Assert.Null(user.CooldownUntil);
        Assert.True(user.LastTimeNotif > DateTime.UtcNow.AddMinutes(-1));
    }

    private HelloVideoPlaybackOutcomeListener Listener() =>
        new(_factory, _activity.Object, NullLogger<HelloVideoPlaybackOutcomeListener>.Instance);

    private async Task SeedAsync(
        Guid correlationId,
        DateTime? LastTimeNotif = null,
        int consecutiveFailures = 0,
        DateTime? cooldownUntil = null,
        string? lastAttemptStatus = HelloVideoAttemptStatus.Pending
    )
    {
        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        db.HelloVideosUsers.Add(
            new HelloVideosUsers
            {
                TwitchId = "123456789",
                MediaInfoId = Guid.NewGuid(),
                LastTimeNotif = LastTimeNotif ?? DateTime.UtcNow.AddDays(-3),
                LastAttemptAt = DateTime.UtcNow.AddMinutes(-2),
                LastAttemptStatus = lastAttemptStatus,
                LastAttemptCorrelationId = correlationId,
                ConsecutiveFailures = consecutiveFailures,
                CooldownUntil = cooldownUntil,
                TwitchUser = new TwitchUserEntity
                {
                    TwitchId = "123456789",
                    UserLogin = "pyro",
                    DisplayName = "Pyro",
                },
            }
        );

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static OverlayPlaybackReportedEvent Report(
        Guid correlationId,
        bool success,
        string? error = null
    ) =>
        new()
        {
            CorrelationId = correlationId,
            EventName = "Alert",
            Success = success,
            Error = error,
            Attempts = success ? 1 : 2,
        };
}
