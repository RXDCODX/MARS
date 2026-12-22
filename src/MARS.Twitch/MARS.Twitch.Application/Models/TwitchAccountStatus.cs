using MARS.Twitch.Domain.Entities;

namespace MARS.Twitch.Application.Models;

public class TwitchAccountStatus
{
    public TwitchAccountKind? AccountKind { get; set; }
    public string? AccountId { get; set; }
    public string? Login { get; set; }
    public string? DisplayName { get; set; }
    public bool HasToken { get; set; }
    public bool IsTokenValid { get; set; }
    public bool NeedsReauth { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
}
