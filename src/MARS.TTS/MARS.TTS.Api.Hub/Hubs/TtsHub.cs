using MARS.Shared.Contracts.TTS;
using MARS.TTS.Application.Ports;
using Microsoft.AspNetCore.SignalR;

namespace MARS.TTS.Api.Hub.Hubs;

/// <summary>
/// Хаб плеера TTS. Подключения считаются, чтобы очередь не синтезировала
/// звук, который никто не слушает (<see cref="MARS.TTS.Application.Ports.ITtsHubPresence"/>).
/// </summary>
public sealed class TtsHub(TtsHubPresence presence, ITtsQueue queue)
    : Microsoft.AspNetCore.SignalR.Hub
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

    /// <summary>
    /// Отдаёт текущее состояние плеера. Клиент, подключившийся позже, не видел
    /// прошлых широковещательных событий и без этого не узнает про общий mute.
    /// </summary>
    public TtsPlaybackState GetState()
    {
        var state = new TtsPlaybackState { IsStopped = queue.IsStopped, Volume = queue.Volume };
        return state;
    }
}
