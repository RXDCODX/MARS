namespace MARS.Twitch.Application.Models;

public sealed class VoiceClipTriggerResponse
{
    public VoiceClipHistoryEntryDto Entry { get; set; } = new();
    public int CooldownRemainingSeconds { get; set; }
}
