using MARS.Shared.Contracts.Models;
using MARS.WaifuGacha.Models;

namespace MARS.Shared.Contracts.Alerts;

using MARS.Twitch.Models;

public class FrogRollEvent : OverlayEventAbstract
{
    public FrogDto? Frog { get; set; }
    public TwitchUserDto? User { get; set; }
}
