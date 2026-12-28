using MARS.Twitch.Application.Models;

namespace MARS.Twitch.Infrastructure.Services.VoiceClips;

public sealed class VoiceClipTriggerOutcome
{
    public VoiceClipHistoryEntryDto? Entry { get; set; }
    public string? Error { get; set; }
    public bool CooldownBlocked { get; set; }
    public int CooldownRemainingSeconds { get; set; }
}
