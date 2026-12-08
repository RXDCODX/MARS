using MARS.Discord.Application.Ports;
using MARS.Shared.Contracts.TTS;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Заглушка хаба TTS: тесты сами решают, когда пришли аудио, стоп или
/// состояние, поэтому сеть и SignalR не нужны.
/// </summary>
internal sealed class FakeTtsHubClient : ITtsHubClient
{
    public bool IsConnected { get; private set; }

    public TtsPlaybackState? State { get; set; }

    public int ConnectCalls { get; private set; }

    public int DisconnectCalls { get; private set; }

    public event Action<byte[], string>? AudioReceived;

    public event Action? Stopped;

    public event Action<bool>? StateChanged;

    public event Action? Reconnected;

    public Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
    {
        ConnectCalls++;
        var started = !IsConnected;
        IsConnected = true;
        return Task.FromResult(started);
    }

    public Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        DisconnectCalls++;
        IsConnected = false;
        return Task.CompletedTask;
    }

    public Task<TtsPlaybackState?> GetStateAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(State);

    public void RaiseAudio(byte[] pcm, string text) => AudioReceived?.Invoke(pcm, text);

    public void RaiseStopped() => Stopped?.Invoke();

    public void RaiseStateChanged(bool isStopped) => StateChanged?.Invoke(isStopped);

    public void RaiseReconnected() => Reconnected?.Invoke();
}
