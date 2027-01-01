namespace MARS.SoundRequest.Domain.Entities;

/// <summary>
/// Трек, который играет в браузере пользователя. Не хранится в БД.
/// </summary>
public class BrowserTrackInfo
{
    public string Source { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? Artist { get; set; }

    public string? Album { get; set; }

    public string? ArtworkUrl { get; set; }

    public string? Url { get; set; }

    public double? DurationSeconds { get; set; }

    public double PositionSeconds { get; set; }

    /// <summary>Момент получения отчёта сервером в ISO-8601 UTC.</summary>
    public string ReportedAtUtc { get; set; } = string.Empty;
}
