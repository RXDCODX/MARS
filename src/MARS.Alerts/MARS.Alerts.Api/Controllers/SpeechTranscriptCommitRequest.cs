namespace MARS.Alerts.Api.Controllers;

/// <summary>
/// Тело запроса подтверждённого распознанного текста.
/// </summary>
public sealed class SpeechTranscriptCommitRequest
{
    public string? SessionId { get; set; }
    public string? Text { get; set; }
}
