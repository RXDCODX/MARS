using MARS.Telegram.Application.Configuration;
using Microsoft.Extensions.Options;

namespace MARS.Telegram.Infrastructure.MTProto.PyroAlerts;

/// <summary>
/// Скользящие лимиты алертов и напоминаний о доступе.
/// </summary>
/// <remarks>
/// Состояние живёт в памяти процесса: сервис бота один, а окно в минуту
/// переживать рестарт не обязано. Часы внедряются, чтобы лимит проверялся тестом
/// без ожидания.
/// </remarks>
public sealed class PyroAlertsRateLimiter(
    IOptionsMonitor<TelegramConfiguration> options,
    TimeProvider timeProvider
)
{
    private readonly Lock _sync = new();
    private readonly Dictionary<long, Queue<DateTimeOffset>> _perUser = [];
    private readonly Queue<DateTimeOffset> _global = [];
    private readonly Dictionary<long, DateTimeOffset> _lastRefusal = [];

    /// <summary>
    /// Пытается занять место в окне. <paramref name="reason"/> заполняется при
    /// отказе: <c>per-user</c> или <c>global</c>.
    /// </summary>
    public bool TryAcquire(long userId, out string reason)
    {
        var now = timeProvider.GetUtcNow();
        var windowStart = now.AddMinutes(-1);
        var configuration = options.CurrentValue;

        lock (_sync)
        {
            Trim(_global, windowStart);

            if (!_perUser.TryGetValue(userId, out var userQueue))
            {
                userQueue = new Queue<DateTimeOffset>();
                _perUser[userId] = userQueue;
            }

            Trim(userQueue, windowStart);

            if (
                configuration.PyroAlertsPerUserPerMinute > 0
                && userQueue.Count >= configuration.PyroAlertsPerUserPerMinute
            )
            {
                reason = "per-user";
                return false;
            }

            if (
                configuration.PyroAlertsGlobalPerMinute > 0
                && _global.Count >= configuration.PyroAlertsGlobalPerMinute
            )
            {
                reason = "global";
                return false;
            }

            userQueue.Enqueue(now);
            _global.Enqueue(now);
            reason = string.Empty;
            return true;
        }
    }

    /// <summary>Пора ли ответить в личке, что доступа нет.</summary>
    public bool ShouldSendRefusal(long userId)
    {
        var now = timeProvider.GetUtcNow();
        var throttle = TimeSpan.FromMinutes(
            Math.Max(1, options.CurrentValue.PyroAlertsDmRefusalThrottleMinutes)
        );

        lock (_sync)
        {
            if (_lastRefusal.TryGetValue(userId, out var last) && now - last < throttle)
            {
                return false;
            }

            _lastRefusal[userId] = now;
            return true;
        }
    }

    private static void Trim(Queue<DateTimeOffset> queue, DateTimeOffset windowStart)
    {
        while (queue.Count > 0 && queue.Peek() < windowStart)
        {
            queue.Dequeue();
        }
    }
}
