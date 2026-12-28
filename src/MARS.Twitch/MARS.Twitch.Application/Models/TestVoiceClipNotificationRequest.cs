namespace MARS.Twitch.Application.Models;

public sealed class TestVoiceClipNotificationRequest
{
    public bool NotifyTwitchChat { get; set; }
    public bool NotifyTelegram { get; set; }
    public string? TwitchNotificationTemplate { get; set; }
    public string? TelegramNotificationTemplate { get; set; }
}
