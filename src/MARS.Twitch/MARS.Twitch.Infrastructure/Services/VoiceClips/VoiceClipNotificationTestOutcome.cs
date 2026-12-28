using MARS.Twitch.Application.Models;

namespace MARS.Twitch.Infrastructure.Services.VoiceClips;

public sealed class VoiceClipNotificationTestOutcome
{
    public VoiceClipNotificationTestResponse? Response { get; set; }
    public string? Error { get; set; }
}
