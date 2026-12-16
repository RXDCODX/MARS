using MARS.AudioController.Application.Ports;

namespace MARS.AudioController.Integration.Tests.Fakes;

internal sealed class FakeAudioDeviceService : IAudioDeviceService
{
    public float Volume { get; set; } = 0.4f;

    public bool IsMuted { get; set; }

    public string DeviceName { get; set; } = "Test Microphone";

    public Task<float> GetVolumeAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Volume);

    public Task SetVolumeAsync(float volume, CancellationToken cancellationToken = default)
    {
        Volume = volume;
        IsMuted = false;
        return Task.CompletedTask;
    }

    public Task SetVolumeToMaxAsync(CancellationToken cancellationToken = default)
    {
        Volume = 1f;
        IsMuted = false;
        return Task.CompletedTask;
    }

    public Task<string> GetDeviceNameAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(DeviceName);

    public Task<bool> IsMutedAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(IsMuted);
}
