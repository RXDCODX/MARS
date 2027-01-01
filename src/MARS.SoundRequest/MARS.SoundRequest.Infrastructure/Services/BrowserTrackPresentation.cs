using MARS.SoundRequest.Domain.Entities;

namespace MARS.SoundRequest.Infrastructure.Services;

/// <summary>
/// Решает, показывать ли браузерный трек в текущем состоянии SoundRequest.
/// </summary>
public sealed class BrowserTrackPresentation(
    BrowserTrackStore browserTracks,
    SoundRequestUserQueue queue
)
{
    public async Task<bool> IsSoundRequestEmptyAsync(PlayerState state)
    {
        var isEmpty = false;

        if (state.CurrentQueueItem is null && state.State != PlaybackState.Stopped)
        {
            isEmpty = await queue.GetQueueCountAsync() == 0;
        }

        return isEmpty;
    }

    public async Task<BrowserTrackInfo?> GetVisibleAsync(PlayerState state)
    {
        BrowserTrackInfo? result = null;

        if (
            state.CurrentQueueItem is null
            && state.State != PlaybackState.Stopped
            && browserTracks.GetActive() is { } active
            && await queue.GetQueueCountAsync() == 0
        )
        {
            result = active;
        }

        return result;
    }

    public BrowserTrackInfo? GetVisible(PlayerState state)
    {
        BrowserTrackInfo? result = null;

        if (
            state.CurrentQueueItem is null
            && state.State != PlaybackState.Stopped
            && browserTracks.GetActive() is { } active
            && queue.GetQueueCountAsync().GetAwaiter().GetResult() == 0
        )
        {
            result = active;
        }

        return result;
    }

    public async Task<PlayerState> EnrichAsync(PlayerState state)
    {
        state.BrowserTrack = await GetVisibleAsync(state);
        return state;
    }
}
