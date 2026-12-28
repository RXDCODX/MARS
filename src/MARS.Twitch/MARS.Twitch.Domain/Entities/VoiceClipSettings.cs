using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using MARS.Shared.Constants.Twitch;

namespace MARS.Twitch.Domain.Entities;

public class VoiceClipSettings
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; set; } = VoiceClipConstants.SettingsId;

    public string[] Phrases { get; set; } = [];

    public string Language { get; set; } = VoiceClipConstants.DefaultLanguage;

    public int CooldownSeconds { get; set; } = VoiceClipConstants.DefaultCooldownSeconds;

    public int Sensitivity { get; set; } = VoiceClipConstants.DefaultSensitivity;

    public DateTime? LastAutoTriggeredAtUtc { get; set; }

    public bool NotifyTwitchChat { get; set; }

    public bool NotifyTelegram { get; set; }

    public string TwitchNotificationTemplate { get; set; } =
        VoiceClipConstants.DefaultTwitchNotificationTemplate;

    public string TelegramNotificationTemplate { get; set; } =
        VoiceClipConstants.DefaultTelegramNotificationTemplate;
}
