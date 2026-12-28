namespace MARS.Twitch.Application.Models;

public sealed class UpdateVoiceClipSettingsRequest
{
    public string[]? Phrases { get; set; }
    public string? Language { get; set; }
    public int? CooldownSeconds { get; set; }
    public int? Sensitivity { get; set; }
}
