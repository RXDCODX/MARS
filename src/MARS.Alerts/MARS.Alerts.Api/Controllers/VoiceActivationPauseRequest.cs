namespace MARS.Alerts.Api.Controllers;

/// <summary>
/// Тело запроса паузы голосовой активации.
/// </summary>
public sealed class VoiceActivationPauseRequest
{
    public bool Paused { get; set; }
}
