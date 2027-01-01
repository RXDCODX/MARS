using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Domain.Entities;

namespace MARS.SoundRequest.Infrastructure.Services;

/// <summary>
/// Применяет отчёты браузера и публикует обновление состояния, когда оно видимо.
/// </summary>
public sealed class BrowserTrackStateService(
    BrowserTrackStore browserTracks,
    BrowserTrackPresentation presentation,
    StateManager stateManager
)
{
    public BrowserTrackInfo? GetVisible(PlayerState state) => presentation.GetVisible(state);

    public async Task<bool> ApplyAsync(BrowserTrackReport report)
    {
        var changed = report.Playing
            ? browserTracks.Report(report)
            : browserTracks.Clear(report.TabId, report.StartedAt);

        if (changed)
        {
            await NotifyIfSoundRequestEmptyAsync();
        }

        return changed;
    }

    public async Task<bool> ExpireIfNeededAsync()
    {
        var removed = browserTracks.RemoveExpired();

        if (removed)
        {
            await NotifyIfSoundRequestEmptyAsync();
        }

        return removed;
    }

    private async Task NotifyIfSoundRequestEmptyAsync()
    {
        var state = stateManager.GetState();
        if (await presentation.IsSoundRequestEmptyAsync(state))
        {
            await stateManager.NotifyStateChangedAsync();
        }
    }
}
