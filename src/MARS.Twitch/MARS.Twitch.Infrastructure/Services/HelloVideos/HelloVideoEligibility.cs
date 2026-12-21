using MARS.Shared.Constants.Twitch;

namespace MARS.Twitch.Infrastructure.Services.HelloVideos;

/// <summary>
/// Правила eligibility для ежедневного hello-video.
/// Вынесено отдельно, чтобы логику можно было покрыть тестами без БД и Twitch.
/// </summary>
public static class HelloVideoEligibility
{
    /// <summary>Базовый кулдаун после провала показа.</summary>
    private const int BaseCooldownMinutes = 10;

    /// <summary>Потолок экспоненциального кулдауна.</summary>
    private const int MaxCooldownHours = 6;

    /// <summary>
    /// Аудит №17: сравнение <c>LastTimeNotif.Day != now.Day</c> учитывало только
    /// номер дня в месяце, поэтому 1-го числа каждого месяца приветствие
    /// подавлялось. Сравниваем полную дату (год/месяц/день).
    /// </summary>
    public static bool ShouldNotify(DateTime lastNotifiedAt, DateTime now)
    {
        var lastDate = lastNotifiedAt.Date;
        var currentDate = now.Date;

        // Уведомляем, если это не тот же календарный день. Ветка lastDate > currentDate
        // (часы разъехались или LastTimeNotif из будущего) тоже даёт true: иначе
        // пользователь блокировался бы на дни вперёд.
        return lastDate != currentDate;
    }

    /// <summary>
    /// Есть ли незавершённая попытка. Пока подтверждение не пришло, повторная
    /// отправка запрещена — иначе каждое сообщение зрителя запускало бы новый
    /// алерт поверх уже играющего.
    /// </summary>
    public static bool IsPending(
        string? lastAttemptStatus,
        DateTime? lastAttemptAt,
        DateTime now,
        TimeSpan window
    )
    {
        return string.Equals(
                lastAttemptStatus,
                HelloVideoAttemptStatus.Pending,
                StringComparison.Ordinal
            )
            && lastAttemptAt is not null
            && now - lastAttemptAt.Value < window;
    }

    /// <summary>Действует ли пауза после провала.</summary>
    public static bool IsInCooldown(DateTime? cooldownUntil, DateTime now)
    {
        return cooldownUntil is not null && cooldownUntil.Value > now;
    }

    /// <summary>
    /// Момент окончания паузы: 10 минут за первый провал подряд, удвоение за
    /// каждый следующий, потолок — 6 часов.
    /// </summary>
    public static DateTime NextCooldown(DateTime now, int consecutiveFailures)
    {
        var exponent = Math.Clamp(consecutiveFailures - 1, 0, 16);
        var minutes = Math.Min(BaseCooldownMinutes * Math.Pow(2, exponent), MaxCooldownHours * 60);

        return now.AddMinutes(minutes);
    }
}
