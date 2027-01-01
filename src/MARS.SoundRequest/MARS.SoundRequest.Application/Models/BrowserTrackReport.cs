namespace MARS.SoundRequest.Application.Models;

/// <summary>
/// Проверенный отчёт браузера о текущем треке.
/// </summary>
public class BrowserTrackReport
{
    public string Source { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? Artist { get; set; }

    public string? Album { get; set; }

    public string? ArtworkUrl { get; set; }

    public string? Url { get; set; }

    public double? DurationSeconds { get; set; }

    public double PositionSeconds { get; set; }

    public bool Playing { get; set; }

    public string TabId { get; set; } = string.Empty;

    public long StartedAt { get; set; }
}
