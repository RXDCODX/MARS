namespace MARS.Twitch.Application.Models;

/// <summary>
/// Текущий прогноз Channel Points в форме, которую читает оверлей.
/// </summary>
public class PredictionSnapshotDto
{
    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Phase { get; set; } = string.Empty;

    public string? StartedAt { get; set; }

    public string? LocksAt { get; set; }

    public string? EndedAt { get; set; }

    public string? WinningOutcomeId { get; set; }

    public List<PredictionOutcomeDto> Outcomes { get; set; } = [];
}
