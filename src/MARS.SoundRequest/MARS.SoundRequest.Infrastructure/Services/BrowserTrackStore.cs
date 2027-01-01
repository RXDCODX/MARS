using MARS.Shared.Constants.SoundRequest;
using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Domain.Entities;

namespace MARS.SoundRequest.Infrastructure.Services;

/// <summary>
/// Недолговечный отчёт браузера о текущем треке. Живёт только в памяти.
/// </summary>
public sealed class BrowserTrackStore(TimeProvider timeProvider)
{
    private readonly object _gate = new();
    private StoredBrowserTrack? _active;

    /// <summary>
    /// Принимает отчёт о воспроизведении. Устаревший <c>startedAt</c> игнорируется.
    /// </summary>
    /// <returns><c>true</c>, если активный отчёт изменён.</returns>
    public bool Report(BrowserTrackReport report)
    {
        var accepted = false;

        lock (_gate)
        {
            var now = timeProvider.GetUtcNow();
            if (_active is not null && IsExpired(_active, now))
            {
                _active = null;
            }

            if (_active is null || report.StartedAt >= _active.StartedAt)
            {
                _active = new StoredBrowserTrack(report, now);
                accepted = true;
            }
        }

        return accepted;
    }

    /// <summary>
    /// Очищает отчёт только при совпадении вкладки и <c>startedAt</c>.
    /// </summary>
    public bool Clear(string tabId, long startedAt)
    {
        var cleared = false;

        lock (_gate)
        {
            if (_active is null)
            {
                return false;
            }

            if (IsExpired(_active, timeProvider.GetUtcNow()))
            {
                return false;
            }

            if (
                _active.StartedAt == startedAt
                && string.Equals(_active.TabId, tabId, StringComparison.Ordinal)
            )
            {
                _active = null;
                cleared = true;
            }
        }

        return cleared;
    }

    /// <summary>Активный и ещё свежий отчёт или <c>null</c>.</summary>
    public BrowserTrackInfo? GetActive()
    {
        BrowserTrackInfo? result = null;

        lock (_gate)
        {
            if (_active is not null && !IsExpired(_active, timeProvider.GetUtcNow()))
            {
                result = _active.ToInfo();
            }
        }

        return result;
    }

    /// <summary>
    /// Убирает истёкший отчёт по таймеру.
    /// </summary>
    /// <returns><c>true</c>, если отчёт был удалён.</returns>
    public bool RemoveExpired()
    {
        var removed = false;

        lock (_gate)
        {
            if (_active is not null && IsExpired(_active, timeProvider.GetUtcNow()))
            {
                _active = null;
                removed = true;
            }
        }

        return removed;
    }

    private static bool IsExpired(StoredBrowserTrack track, DateTimeOffset now) =>
        now - track.ReportedAtUtc > TimeSpan.FromSeconds(BrowserTrackConstants.TtlSeconds);

    private sealed class StoredBrowserTrack(BrowserTrackReport report, DateTimeOffset reportedAtUtc)
    {
        public string Source { get; } = report.Source;

        public string Title { get; } = report.Title;

        public string? Artist { get; } = report.Artist;

        public string? Album { get; } = report.Album;

        public string? ArtworkUrl { get; } = report.ArtworkUrl;

        public string? Url { get; } = report.Url;

        public double? DurationSeconds { get; } = report.DurationSeconds;

        public double PositionSeconds { get; } = report.PositionSeconds;

        public string TabId { get; } = report.TabId;

        public long StartedAt { get; } = report.StartedAt;

        public DateTimeOffset ReportedAtUtc { get; } = reportedAtUtc;

        public BrowserTrackInfo ToInfo() =>
            new()
            {
                Source = Source,
                Title = Title,
                Artist = Artist,
                Album = Album,
                ArtworkUrl = ArtworkUrl,
                Url = Url,
                DurationSeconds = DurationSeconds,
                PositionSeconds = PositionSeconds,
                ReportedAtUtc = ReportedAtUtc.UtcDateTime.ToString("O"),
            };
    }
}
