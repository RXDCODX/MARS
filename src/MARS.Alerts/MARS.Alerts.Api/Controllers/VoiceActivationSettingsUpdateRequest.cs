namespace MARS.Alerts.Api.Controllers;

/// <summary>
/// Тело запроса сохранения настроек голосовой активации.
/// </summary>
public sealed class VoiceActivationSettingsUpdateRequest
{
    public int GlobalCooldownSeconds { get; set; }
    public int PerAlertCooldownSeconds { get; set; }
    public int TranscriptWindowWords { get; set; }
}
