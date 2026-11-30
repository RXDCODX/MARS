using MARS.Shared.Contracts.Models;
using MARS.WaifuGacha.Models;

namespace MARS.Shared.Contracts.Alerts;

using MARS.Twitch.Models;

public class MikuRollEvent : OverlayEventAbstract
{
    public MikuModuleDto? Module { get; set; }
    public TwitchUserDto? User { get; set; }
    public int CollectedCount { get; set; }
    public int TotalCount { get; set; }
}
