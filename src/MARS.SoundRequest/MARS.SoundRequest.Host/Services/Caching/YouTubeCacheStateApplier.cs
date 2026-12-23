using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Constants.SoundRequest;
using MARS.Shared.Kernel.Observability;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Infrastructure.Services.YouTubeCache;
using Microsoft.EntityFrameworkCore;
using SoundTrackInfo = MARS.SoundRequest.Domain.Entities.BaseTrackInfo;

namespace MARS.SoundRequest.Host.Services.Caching;

/// <summary>
/// Применяет локальные события кеша YouTube к трекам, текущему состоянию и
/// очереди. Заменяет прежний RabbitMQ-листенер.
/// </summary>
public sealed class YouTubeCacheStateApplier(
    IDbContextFactory<MediaDbContext> dbFactory,
    MainPlayer mainPlayer,
    SoundRequestNotifier notifier,
    YouTubeCacheRelay relay,
    IBusinessActivityLogger businessActivity,
    ILogger<YouTubeCacheStateApplier> logger
) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        relay.Completed += HandleCompletedAsync;
        relay.Removed += HandleRemovedAsync;

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        relay.Completed -= HandleCompletedAsync;
        relay.Removed -= HandleRemovedAsync;

        return Task.CompletedTask;
    }

    private async Task HandleCompletedAsync(YouTubeCacheCompletion completion)
    {
        var kind = YouTubeCachePaths.KindName(completion.Kind);
        var status = completion.Succeeded ? "ready" : "failed";

        await using var db = await dbFactory.CreateDbContextAsync();
        var candidates = await db
            .Tracks.Where(track =>
                track.VideoId == completion.VideoId
                || (
                    track.VideoId != null
                    && (
                        track.VideoId.StartsWith(MediaCacheIdentityConstants.SoundCloudIdPrefix)
                        || track.VideoId.StartsWith(MediaCacheIdentityConstants.YandexMusicIdPrefix)
                        || track.VideoId.StartsWith(MediaCacheIdentityConstants.SpotifyIdPrefix)
                    )
                )
            )
            .ToListAsync();
        var tracks = candidates
            .Where(track => MediaCacheIdentity.MatchesCacheKey(track, completion.VideoId))
            .ToList();

        if (tracks.Count == 0)
        {
            return;
        }

        var hasChanges = false;
        foreach (var track in tracks)
        {
            hasChanges |= Apply(
                track,
                kind,
                status,
                completion.MediaUrl,
                completion.ReplacesReadyMedia
            );
        }

        if (hasChanges)
        {
            await db.SaveChangesAsync();
        }

        var currentTrack = mainPlayer.GetState().CurrentQueueItem?.Track;

        if (hasChanges && RefersToCacheKey(currentTrack, completion.VideoId))
        {
            await mainPlayer.RefreshCurrentQueueItemAsync();
        }

        var queue = await mainPlayer.GetQueueAsync();
        await notifier.NotifyAllQueueChangedAsync(queue);

        currentTrack = mainPlayer.GetState().CurrentQueueItem?.Track;
        if (
            currentTrack is not null
            && RefersToCacheKey(currentTrack, completion.VideoId)
            && string.Equals(currentTrack.CacheStatus, "failed", StringComparison.Ordinal)
            && string.IsNullOrWhiteSpace(currentTrack.MediaUrl)
        )
        {
            logger.LogError(
                "Кеш медиа окончательно не подготовлен для текущего трека {TrackName} (CacheKey: {CacheKey}); пропускаем",
                currentTrack.TrackName,
                completion.VideoId
            );
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "youtube-cache",
                    Action = "playback-skipped",
                    Outcome = BusinessActivityOutcome.Failed,
                    Level = BusinessActivityLevel.Error,
                    ActorType = "service",
                    ActorDisplayName = "MARS.SoundRequest",
                    Platform =
                        MediaCacheIdentity.IsYandexMusicTrack(currentTrack) ? "YandexMusic"
                        : MediaCacheIdentity.IsSpotifyTrack(currentTrack) ? "Spotify"
                        : MediaCacheIdentity.IsSoundCloudTrack(currentTrack) ? "SoundCloud"
                        : "YouTube",
                    SubjectType = "track",
                    SubjectId = currentTrack.Id.ToString(),
                    Summary = "не удалось подготовить трек, пропуск",
                }
            );
            await mainPlayer.OnTrackErrorAsync(currentTrack);
        }
    }

    private async Task HandleRemovedAsync(string cacheKey)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var candidates = await db
            .Tracks.Where(track =>
                track.VideoId == cacheKey
                || (
                    track.VideoId != null
                    && (
                        track.VideoId.StartsWith(MediaCacheIdentityConstants.SoundCloudIdPrefix)
                        || track.VideoId.StartsWith(MediaCacheIdentityConstants.YandexMusicIdPrefix)
                        || track.VideoId.StartsWith(MediaCacheIdentityConstants.SpotifyIdPrefix)
                    )
                )
            )
            .ToListAsync();
        var tracks = candidates
            .Where(track => MediaCacheIdentity.MatchesCacheKey(track, cacheKey))
            .ToList();

        if (tracks.Count == 0)
        {
            return;
        }

        var changed = false;
        foreach (var track in tracks)
        {
            if (
                track.MediaUrl is null
                && track.MediaKind is null
                && string.Equals(track.CacheStatus, "none", StringComparison.Ordinal)
            )
            {
                continue;
            }

            track.MediaUrl = null;
            track.MediaKind = null;
            track.CacheStatus = "none";
            track.UpdatedAt = DateTime.Now;
            changed = true;
        }

        if (changed)
        {
            await db.SaveChangesAsync();
        }

        if (RefersToCacheKey(mainPlayer.GetState().CurrentQueueItem?.Track, cacheKey))
        {
            await mainPlayer.RefreshCurrentQueueItemAsync();
        }

        var queue = await mainPlayer.GetQueueAsync();
        await notifier.NotifyAllQueueChangedAsync(queue);
    }

    private static bool RefersToCacheKey(SoundTrackInfo? track, string cacheKey) =>
        MediaCacheIdentity.MatchesCacheKey(track, cacheKey);

    private static bool Apply(
        SoundTrackInfo track,
        string kind,
        string status,
        string? mediaUrl,
        bool replacesReadyMedia
    )
    {
        var currentStatus = Normalize(track.CacheStatus);
        var currentKind = Normalize(track.MediaKind);

        if (status == "ready")
        {
            if (replacesReadyMedia)
            {
                if (
                    string.Equals(track.MediaUrl, mediaUrl, StringComparison.Ordinal)
                    && string.Equals(track.MediaKind, kind, StringComparison.Ordinal)
                    && currentStatus == "ready"
                )
                {
                    return false;
                }

                track.MediaUrl = mediaUrl;
                track.MediaKind = kind;
                track.CacheStatus = "ready";
                return true;
            }

            if (kind == "audio" && currentStatus == "ready" && currentKind == "video")
            {
                return false;
            }

            if (
                kind == "audio"
                && currentKind == "video"
                && currentStatus is "queued" or "downloading"
            )
            {
                track.MediaUrl = mediaUrl;
                return true;
            }

            track.MediaUrl = mediaUrl;
            track.MediaKind = kind;
            track.CacheStatus = "ready";
            return true;
        }

        if (status == "failed")
        {
            if (currentStatus == "ready")
            {
                return false;
            }

            if (
                kind == "video"
                && currentStatus is "queued" or "downloading"
                && currentKind is "video" or "audio"
                && !string.IsNullOrWhiteSpace(track.MediaUrl)
            )
            {
                track.MediaKind = "audio";
                track.CacheStatus = "ready";
                return true;
            }

            if (
                currentStatus is "queued" or "downloading"
                && currentKind is not ("" or "none")
                && currentKind != kind
            )
            {
                return false;
            }

            track.MediaUrl = null;
            track.MediaKind = null;
            track.CacheStatus = "failed";
            return true;
        }

        if (status.Length > 0 && currentStatus != "ready")
        {
            track.CacheStatus = status;
            return true;
        }

        return false;
    }

    private static string Normalize(string? value) =>
        value?.Trim().ToLowerInvariant() ?? string.Empty;
}
