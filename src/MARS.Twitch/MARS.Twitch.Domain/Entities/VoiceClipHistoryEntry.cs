using System.ComponentModel.DataAnnotations;
using MARS.Shared.Constants.Twitch;

namespace MARS.Twitch.Domain.Entities;

public class VoiceClipHistoryEntry
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    public DateTime CreatedAtUtc { get; set; }

    public string Phrase { get; set; } = string.Empty;

    public string Source { get; set; } = VoiceClipConstants.SourceAuto;

    public string Status { get; set; } = VoiceClipConstants.StatusCreating;

    public string? TwitchClipId { get; set; }

    public string? EditUrl { get; set; }

    public string? ClipUrl { get; set; }

    public string? Error { get; set; }

    public DateTime? NotificationProcessedAtUtc { get; set; }
}
