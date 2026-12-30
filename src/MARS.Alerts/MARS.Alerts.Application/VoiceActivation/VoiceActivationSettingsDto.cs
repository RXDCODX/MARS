namespace MARS.Alerts.Application.VoiceActivation;

/// <summary>
/// Настройки голосовой активации алертов для панели и обработчика событий.
/// </summary>
public sealed class VoiceActivationSettingsDto
{
    public int GlobalCooldownSeconds { get; set; } = 5;
    public int PerAlertCooldownSeconds { get; set; } = 30;
    public int TranscriptWindowWords { get; set; } = 20;
    public bool IsPaused { get; set; }
}
