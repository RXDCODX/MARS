using MARS.Shared.Contracts.Models;
using MARS.WaifuGacha.Models;

namespace MARS.Shared.Contracts.Alerts;

using MARS.Shared.Kernel;

public class ShowCurrentWifeEvent : OverlayEventAbstract
{
    public WaifuDto? Waifu { get; set; }
    public HusbandDto? Husband { get; set; }
}
