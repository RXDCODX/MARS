namespace MARS.Shared.Contracts.Alerts;

using MARS.Shared.Contracts;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Contracts.Models;
using MARS.Shared.Contracts.Models.Media;
using MARS.Shared.Kernel;
using MARS.TTS.Models;

public class PlayTtsEvent : OverlayEventAbstract
{
    public TtsUser? User { get; set; }
    public string Message { get; set; } = "";
}
