using MARS.AudioController.Application.Ports;

namespace MARS.AudioController.Integration.Tests.Fakes;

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
