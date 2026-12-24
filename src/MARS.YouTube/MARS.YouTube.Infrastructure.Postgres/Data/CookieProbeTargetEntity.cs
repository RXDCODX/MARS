namespace MARS.YouTube.Infrastructure.Postgres.Data;

/// <summary>
/// Запомненный трек, на котором реальный вызов yt-dlp упал из-за cookies.
/// Используется как canary-цель живой проверки.
/// </summary>
public sealed class CookieProbeTargetEntity
{
    public string Provider { get; set; } = string.Empty;

    public string Target { get; set; } = string.Empty;

    public int FailureCount { get; set; }

    public DateTime FirstFailedAtUtc { get; set; }

    public DateTime LastFailedAtUtc { get; set; }

    public DateTime? LastCheckedAtUtc { get; set; }

    public string? LastCheckedOutcome { get; set; }

    public string? LastCheckedMessage { get; set; }
}
