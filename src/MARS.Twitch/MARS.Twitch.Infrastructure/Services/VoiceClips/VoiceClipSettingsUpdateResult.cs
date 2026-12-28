using MARS.Twitch.Application.Models;

namespace MARS.Twitch.Infrastructure.Services.VoiceClips;

public sealed class VoiceClipSettingsUpdateResult
{
    public VoiceClipSettingsDto? Settings { get; set; }
    public string? Error { get; set; }
}
