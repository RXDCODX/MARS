namespace MARS.Twitch.Application.Models;

public sealed class VoiceClipSettingsDto
{
    public string[] Phrases { get; set; } = [];
    public string Language { get; set; } = "ru";
    public int CooldownSeconds { get; set; }
    public int Sensitivity { get; set; }
    public string? LastAutoTriggeredAtUtc { get; set; }
    public int CooldownRemainingSeconds { get; set; }
    public bool NotifyTwitchChat { get; set; }
    public bool NotifyTelegram { get; set; }
    public string TwitchNotificationTemplate { get; set; } = string.Empty;
    public string TelegramNotificationTemplate { get; set; } = string.Empty;
}
