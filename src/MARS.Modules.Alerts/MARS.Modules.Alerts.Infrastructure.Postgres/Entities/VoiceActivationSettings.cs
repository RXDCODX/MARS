namespace MARS.Modules.Alerts.Infrastructure.Postgres.Entities;

/// <summary>
/// Настройки голосовой активации алертов: единственная строка на сервис.
/// </summary>
public class VoiceActivationSettings
{
    public int Id { get; set; }

    public bool IsPaused { get; set; }

    public int GlobalCooldownSeconds { get; set; } = 5;

    public int PerAlertCooldownSeconds { get; set; } = 30;

    public int TranscriptWindowWords { get; set; } = 20;

    public DateTime UpdatedAtUtc { get; set; }
}
