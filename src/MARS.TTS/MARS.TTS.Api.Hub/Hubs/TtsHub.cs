using Microsoft.AspNetCore.SignalR;

namespace MARS.TTS.Api.Hub.Hubs;

/// <summary>
/// Хаб плеера TTS. Подключения считаются, чтобы очередь не синтезировала
/// звук, который никто не слушает (<see cref="MARS.TTS.Application.Ports.ITtsHubPresence"/>).
/// </summary>
public sealed class TtsHub(TtsHubPresence presence) : Microsoft.AspNetCore.SignalR.Hub
{
    public override async Task OnConnectedAsync()
    {
        presence.Add();
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        presence.Remove();
        await base.OnDisconnectedAsync(exception);
    }
}
