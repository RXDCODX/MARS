namespace MARS.Twitch.Application.Models;

public sealed class UpdateVoiceClipSettingsRequest
{
    public string[]? Phrases { get; set; }
    public string? Language { get; set; }
    public int? CooldownSeconds { get; set; }
    public int? Sensitivity { get; set; }
    public bool? NotifyTwitchChat { get; set; }
    public bool? NotifyTelegram { get; set; }
    public string? TwitchNotificationTemplate { get; set; }
    public string? TelegramNotificationTemplate { get; set; }
}
