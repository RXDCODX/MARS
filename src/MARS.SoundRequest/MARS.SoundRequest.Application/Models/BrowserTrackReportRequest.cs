namespace MARS.SoundRequest.Application.Models;

/// <summary>
/// Тело запроса <c>POST /api/SoundRequest/userscript/browser-track</c>.
/// </summary>
public class BrowserTrackReportRequest
{
    public string? Source { get; set; }

    public string? Title { get; set; }

    public string? Artist { get; set; }

    public string? Album { get; set; }

    public string? ArtworkUrl { get; set; }

    public string? Url { get; set; }

    public double? DurationSeconds { get; set; }

    public double? PositionSeconds { get; set; }

    public bool? Playing { get; set; }

    public string? TabId { get; set; }

    public long? StartedAt { get; set; }
}
