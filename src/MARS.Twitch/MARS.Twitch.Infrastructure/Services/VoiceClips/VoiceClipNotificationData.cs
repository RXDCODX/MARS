namespace MARS.Twitch.Infrastructure.Services.VoiceClips;

public sealed record VoiceClipNotificationData
{
    public required string Phrase { get; init; }
    public string? ClipUrl { get; init; }
    public string? EditUrl { get; init; }
    public string? ClipId { get; init; }
    public required string Source { get; init; }
    public DateTime CreatedAtUtc { get; init; }
}
