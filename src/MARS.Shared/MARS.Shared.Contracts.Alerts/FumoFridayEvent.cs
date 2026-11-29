using MARS.Shared.Contracts.Models;

namespace MARS.Shared.Contracts.Alerts;

using MARS.Twitch.Models;

public class FumoFridayEvent : OverlayEventAbstract
{
    public TwitchUserDto? User { get; set; }
}
