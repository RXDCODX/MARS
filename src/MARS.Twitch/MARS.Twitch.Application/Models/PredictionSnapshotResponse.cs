namespace MARS.Twitch.Application.Models;

/// <summary>
/// Ответ снимка текущего прогноза канала для оверлея.
/// </summary>
public class PredictionSnapshotResponse
{
    public PredictionSnapshotDto? Prediction { get; set; }
}
