using Microsoft.AspNetCore.SignalR;

namespace MARS.TTS.Api.Hub.Hubs;

public sealed class TtsHub : Microsoft.AspNetCore.SignalR.Hub
{
    public override Task OnConnectedAsync() => base.OnConnectedAsync();
}

public static class TtsHubEvents
{
    public const string AudioReady = "TtsAudioReady";
    public const string StateChanged = "TtsStateChanged";
    public const string Stopped = "TtsStopped";
}
