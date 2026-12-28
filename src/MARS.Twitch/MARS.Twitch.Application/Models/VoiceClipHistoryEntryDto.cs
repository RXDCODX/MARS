namespace MARS.Twitch.Application.Models;

public sealed class VoiceClipHistoryEntryDto
{
    public Guid Id { get; set; }
    public string CreatedAtUtc { get; set; } = string.Empty;
    public string Phrase { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? TwitchClipId { get; set; }
    public string? EditUrl { get; set; }
    public string? ClipUrl { get; set; }
    public string? Error { get; set; }
}
