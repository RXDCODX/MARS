using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Infrastructure.MTProto.PyroAlerts;
using MARS.TestKit;
using Microsoft.Extensions.Options;

namespace MARS.Telegram.Tests.Services;

/// <summary>Скользящие лимиты алертов и напоминаний о доступе.</summary>
public sealed class PyroAlertsRateLimiterTests
{
    private readonly TestClock _clock = new(DateTimeOffset.UnixEpoch);
    private readonly TelegramConfiguration _configuration = new()
    {
        PyroAlertsPerUserPerMinute = 2,
        PyroAlertsGlobalPerMinute = 10,
        PyroAlertsDmRefusalThrottleMinutes = 60,
    };

    [Fact]
    public void PerUserLimitSlidesWithTime()
    {
        var limiter = CreateLimiter();

        Assert.True(limiter.TryAcquire(1, out _));
        Assert.True(limiter.TryAcquire(1, out _));
        Assert.False(limiter.TryAcquire(1, out var reason));
        Assert.Equal("per-user", reason);

        _clock.Advance(TimeSpan.FromSeconds(61));

        Assert.True(limiter.TryAcquire(1, out _));
    }

    [Fact]
    public void GlobalLimitIsSharedAcrossUsers()
    {
        _configuration.PyroAlertsGlobalPerMinute = 3;
        var limiter = CreateLimiter();

        Assert.True(limiter.TryAcquire(1, out _));
        Assert.True(limiter.TryAcquire(2, out _));
        Assert.True(limiter.TryAcquire(3, out _));
        Assert.False(limiter.TryAcquire(4, out var reason));
        Assert.Equal("global", reason);
    }

    [Fact]
    public void RefusalIsSentOncePerThrottleWindow()
    {
        var limiter = CreateLimiter();

        Assert.True(limiter.ShouldSendRefusal(7));
        Assert.False(limiter.ShouldSendRefusal(7));

        _clock.Advance(TimeSpan.FromMinutes(61));

        Assert.True(limiter.ShouldSendRefusal(7));
    }

    /// <summary>
    /// Лимит читается из монитора опций на каждый вызов: новое значение
    /// действует в том же экземпляре лимитера, без перезапуска.
    /// </summary>
    [Fact]
    public void LimitChangeIsObservedWithoutRestart()
    {
        _configuration.PyroAlertsPerUserPerMinute = 1;
        var monitor = new MutableOptionsMonitor<TelegramConfiguration>(_configuration);
        var limiter = new PyroAlertsRateLimiter(monitor, _clock);

        Assert.True(limiter.TryAcquire(1, out _));
        Assert.False(limiter.TryAcquire(1, out var reason));
        Assert.Equal("per-user", reason);

        monitor.Set(
            new TelegramConfiguration
            {
                PyroAlertsPerUserPerMinute = 2,
                PyroAlertsGlobalPerMinute = 10,
            }
        );

        Assert.True(limiter.TryAcquire(1, out _));
        Assert.False(limiter.TryAcquire(1, out var afterChange));
        Assert.Equal("per-user", afterChange);
    }

    private PyroAlertsRateLimiter CreateLimiter() =>
        new(new MutableOptionsMonitor<TelegramConfiguration>(_configuration), _clock);

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }
}
