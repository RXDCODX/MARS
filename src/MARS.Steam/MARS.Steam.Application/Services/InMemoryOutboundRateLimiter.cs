using System.Collections.Concurrent;
using MARS.Steam.Application.Ports;

namespace MARS.Steam.Application.Services;

/// <summary>
/// Антифлуд в памяти процесса.
/// </summary>
/// <remarks>
/// Окно живёт в памяти намеренно: после рестарта одна лишняя ссылка безобидна,
/// а запись в базу на каждое сообщение — нет. Ограничение действует на канал
/// назначения, а не на цель: две цели в одном лобби дают одну ссылку.
/// </remarks>
public sealed class InMemoryOutboundRateLimiter : IOutboundRateLimiter
{
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(10);

    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastSent = new(
        StringComparer.Ordinal
    );

    public bool TryAcquire(string destination, DateTimeOffset now)
    {
        var acquired = false;

        _lastSent.AddOrUpdate(
            destination,
            _ =>
            {
                acquired = true;

                return now;
            },
            (_, previous) =>
            {
                if (now - previous < Window)
                {
                    return previous;
                }

                acquired = true;

                return now;
            }
        );

        return acquired;
    }
}
