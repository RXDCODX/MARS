namespace MARS.Tekken.Application.Models;

public sealed class TekkenStatusDto
{
    public TekkenTargetDto? Target { get; set; }

    public int PollIntervalSeconds { get; set; }

    public bool IsTracking { get; set; }

    public string? ErrorMessage { get; set; }

    public DateTimeOffset? LastSuccessAtUtc { get; set; }

    public TekkenStatsDto? Stats { get; set; }
}
