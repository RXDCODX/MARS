using MARS.Telegram.Application.Configuration;

namespace MARS.Telegram.Infrastructure.MTProto.Services;

/// <summary>
/// Задержка между попытками входа: экспонента с потолком и разбросом.
/// </summary>
/// <remarks>
/// Разброс нужен, чтобы после общего сбоя прокси все повторные попытки не
/// приходили в Telegram одной волной. Формула вынесена отдельно, потому что это
/// единственная часть политики, которую можно проверить без часов и сети.
/// </remarks>
public static class ConnectionRetryDelay
{
    private const int MaxExponent = 16;

    /// <summary>
    /// Задержка перед попыткой номер <paramref name="failures"/> (с нуля).
    /// </summary>
    /// <param name="failures">Сколько попыток подряд уже провалилось.</param>
    /// <param name="options">Начальная и максимальная пауза.</param>
    /// <param name="random">Значение в [0,1) для разброса; в тестах — фиксированное.</param>
    public static TimeSpan Compute(int failures, TelegramConnectionOptions options, double random)
    {
        var initialMilliseconds = Math.Max(1, options.InitialDelaySeconds) * 1000d;
        var maxMilliseconds = Math.Max(initialMilliseconds, options.MaxDelaySeconds * 1000d);
        var exponent = Math.Clamp(failures, 0, MaxExponent);
        var capped = Math.Min(maxMilliseconds, initialMilliseconds * Math.Pow(2, exponent));
        var factor = 0.8 + Math.Clamp(random, 0, 1) * 0.4;

        return TimeSpan.FromMilliseconds(capped * factor);
    }

    /// <summary>Задержка со случайным разбросом.</summary>
    public static TimeSpan Compute(int failures, TelegramConnectionOptions options) =>
        Compute(failures, options, Random.Shared.NextDouble());
}
