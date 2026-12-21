using MARS.Shared.Constants.Shared;
using MARS.Shared.Contracts.TTS;
using MARS.TTS.Api.Hub.Hubs;
using MARS.TTS.Application.Ports;
using Microsoft.AspNetCore.SignalR;

namespace MARS.TTS.Host;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class TtsHubBroadcaster(IHubContext<TtsHub> hub) : ITtsBroadcaster
{
    public Task BroadcastAudioReadyAsync(
        string id,
        string messageId,
        byte[] wav,
        int sampleRate,
        int durationMs,
        object user,
        string text,
        CancellationToken ct = default
    ) =>
        hub.Clients.All.SendAsync(
            TtsHubEvents.AudioReady,
            id,
            messageId,
            wav,
            sampleRate,
            durationMs,
            user,
            text,
            ct
        );

    public Task BroadcastStateChangedAsync(
        bool isStopped,
        double volume,
        CancellationToken ct = default
    ) => hub.Clients.All.SendAsync(TtsHubEvents.StateChanged, isStopped, volume, ct);

    public Task BroadcastStoppedAsync(CancellationToken ct = default) =>
        hub.Clients.All.SendAsync(TtsHubEvents.Stopped, ct);
}
