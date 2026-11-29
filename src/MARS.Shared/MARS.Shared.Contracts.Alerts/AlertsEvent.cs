namespace MARS.Shared.Contracts.Alerts;

using MARS.Shared.Contracts;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Contracts.Models;
using MARS.MediaStorage.Models;
using MARS.Shared.Kernel;

public class AlertsEvent : OverlayEventAbstract
{
    public List<MediaDto> Media { get; set; } = new();
}
