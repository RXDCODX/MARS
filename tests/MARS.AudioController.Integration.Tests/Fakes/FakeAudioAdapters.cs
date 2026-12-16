using MARS.AudioController.Application.Ports;

namespace MARS.AudioController.Integration.Tests;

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

internal sealed class FakeAudioMixerService : IAudioMixerService
{
    public List<string> LastExcludedProcessNames { get; private set; } = [];

    public List<MutedSessionInfo> Sessions { get; } =
    [new(1234, "chrome", "Chrome"), new(5678, "spotify", "Spotify")];

    public bool ThrowOnMute { get; set; }

    public Task<IReadOnlyList<string>> MuteAsync(
        IReadOnlyList<string> excludedProcessNames,
        CancellationToken cancellationToken = default
    )
    {
        if (ThrowOnMute)
        {
            throw new InvalidOperationException("Audio session manager unavailable");
        }

        LastExcludedProcessNames = excludedProcessNames.ToList();
        return Task.FromResult<IReadOnlyList<string>>(["chrome", "spotify"]);
    }

    public Task<int> UnmuteAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Sessions.Count);

    public Task<IReadOnlyList<MutedSessionInfo>> GetMutedSessionsAsync(
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<MutedSessionInfo>>(Sessions);
}
