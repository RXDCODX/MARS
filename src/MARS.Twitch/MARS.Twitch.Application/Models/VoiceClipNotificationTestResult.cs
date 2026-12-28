namespace MARS.Twitch.Application.Models;

public sealed class VoiceClipNotificationTestResult
{
    public string Channel { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}
