namespace MARS.Tekken.Application.Models;

public sealed class TekkenOverlayDto
{
    public bool IsTracking { get; set; }

    public TekkenTargetDto? Target { get; set; }

    public TekkenStatsDto? Stats { get; set; }

    public string? ErrorMessage { get; set; }

    public DateTimeOffset? LastSuccessAtUtc { get; set; }
}
