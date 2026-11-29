using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Contracts.Models;
using MARS.MediaStorage.Models;

namespace MARS.Shared.Contracts.Alerts;

using MARS.Shared.Contracts;
using MARS.Shared.Contracts.Alerts;
using MARS.Twitch.Models;

public class GaoAlertEvent : OverlayEventAbstract
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public TwitchUserDto? TwitchUser { get; set; }
    public bool IsJustText { get; set; }
    public string? JustText { get; set; }
}
