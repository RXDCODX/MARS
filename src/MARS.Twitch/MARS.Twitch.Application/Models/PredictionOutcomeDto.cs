namespace MARS.Twitch.Application.Models;

/// <summary>
/// Вариант исхода прогноза Channel Points.
/// </summary>
public class PredictionOutcomeDto
{
    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Color { get; set; } = string.Empty;

    public int ChannelPoints { get; set; }
}
