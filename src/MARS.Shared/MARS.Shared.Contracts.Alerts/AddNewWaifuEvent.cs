using MARS.Shared.Contracts.Models;
using MARS.WaifuGacha.Models;

namespace MARS.Shared.Contracts.Alerts;

using MARS.Twitch.Models;

public class AddNewWaifuEvent : OverlayEventAbstract
{
    public WaifuDto? Waifu { get; set; }
    public TwitchUserDto? User { get; set; }
    public string DisplayName { get; set; } = "";
    public string Color { get; set; } = "";
}
