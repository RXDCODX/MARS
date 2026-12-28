namespace MARS.Twitch.Application.Models;

public sealed class VoiceClipNotificationTestResponse
{
    public IReadOnlyList<VoiceClipNotificationTestResult> Results { get; set; } = [];
}
