using MARS.Shared.Contracts.Models;
using MARS.WaifuGacha.Domain.Entities;

namespace MARS.Shared.Contracts.Alerts;

using MARS.Twitch.Models;

public class FrogRollEvent : OverlayEventAbstract
{
    public Frog? Frog { get; set; }
    public TwitchUserDto? User { get; set; }
}
