using Microsoft.AspNetCore.SignalR;

namespace MARS.TTS.Api.Hub.Hubs;

public sealed class TtsHub : Microsoft.AspNetCore.SignalR.Hub
{
    public override Task OnConnectedAsync() => base.OnConnectedAsync();
}
