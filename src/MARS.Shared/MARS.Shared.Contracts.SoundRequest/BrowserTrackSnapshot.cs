namespace MARS.Shared.Contracts.SoundRequest;

/// <summary>
/// Трек, который играет в браузере, в форме, которую получают клиенты.
/// </summary>
public class BrowserTrackSnapshot
{
    public string Source { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? Artist { get; set; }

    public string? Album { get; set; }

    public string? ArtworkUrl { get; set; }

    public string? Url { get; set; }

    public double? DurationSeconds { get; set; }

    public double PositionSeconds { get; set; }

    public string ReportedAtUtc { get; set; } = string.Empty;
}
