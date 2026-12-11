using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Contracts.Messaging;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using SoundTrackInfo = MARS.SoundRequest.Domain.Entities.BaseTrackInfo;

namespace MARS.SoundRequest.Host.Services.Messaging;

/// <summary>
/// Реакция SoundRequest на готовность RAM-кеша YouTube.
/// </summary>
/// <remarks>
/// Событие приходит отдельно для <c>audio</c> и <c>video</c>. Трек хранит один
/// «лучший» вид, поэтому <c>video</c> перекрывает <c>audio</c>, а отказ одного
/// вида не затирает уже готовый другой.
/// </remarks>
public sealed class YouTubeMediaCacheCompletedListener(
    IDbContextFactory<MediaDbContext> dbFactory,
    MainPlayer mainPlayer,
    SoundRequestNotifier notifier,
    ILogger<YouTubeMediaCacheCompletedListener> logger
) : MarsEventListener<YouTubeMediaCacheCompletedEvent>
{
    public override async Task Handle(
        YouTubeMediaCacheCompletedEvent message,
        CancellationToken cancellationToken
    )
    {
        if (message is null || string.IsNullOrWhiteSpace(message.VideoId))
        {
            return;
        }

        var kind = Normalize(message.Kind);
        var status = Normalize(message.Status);

        if (kind is not ("audio" or "video"))
        {
            logger.LogWarning(
                "YouTube cache event for {VideoId} has unknown kind {Kind}",
                message.VideoId,
                message.Kind
            );
            return;
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var tracks = await db
            .Tracks.Where(track => track.VideoId == message.VideoId)
            .ToListAsync(cancellationToken);

        if (tracks.Count == 0)
        {
            logger.LogDebug(
                "YouTube cache event for {VideoId} ignored: no tracks reference it",
                message.VideoId
            );
            return;
        }

        var hasChanges = false;

        foreach (var track in tracks)
        {
            hasChanges |= Apply(track, kind, status, message.MediaUrl);
        }

        if (hasChanges)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        // Оверлей читает трек из PlayerStateChange, а не из QueueChanged:
        // без повторной публикации свежие mediaUrl/cacheStatus не доехали бы
        // до текущего элемента очереди.
        var currentTrack = mainPlayer.GetState().CurrentQueueItem?.Track;

        if (hasChanges && RefersToVideo(currentTrack, message.VideoId))
        {
            await mainPlayer.RefreshCurrentQueueItemAsync();
        }

        var queue = await mainPlayer.GetQueueAsync();
        await notifier.NotifyAllQueueChangedAsync(queue);
    }

    private static bool RefersToVideo(SoundTrackInfo? track, string videoId)
    {
        if (track is null)
        {
            return false;
        }

        return (
                YouTubeVideoId.TryExtract(track.VideoId, out var byId)
                && string.Equals(byId, videoId, StringComparison.OrdinalIgnoreCase)
            )
            || (
                YouTubeVideoId.TryExtract(track.Url?.ToString(), out var byUrl)
                && string.Equals(byUrl, videoId, StringComparison.OrdinalIgnoreCase)
            );
    }

    /// <summary>
    /// Схлопывает состояние одного вида в поля трека. Возвращает <c>true</c>,
    /// если запись изменилась.
    /// </summary>
    private static bool Apply(SoundTrackInfo track, string kind, string status, string? mediaUrl)
    {
        var currentStatus = Normalize(track.CacheStatus);
        var currentKind = Normalize(track.MediaKind);

        if (status == "ready")
        {
            // Аудио не должно затирать уже готовое видео: видеорежим оверлея
            // важнее, а audio-ссылка остаётся валидной альтернативой.
            if (kind == "audio" && currentStatus == "ready" && currentKind == "video")
            {
                return false;
            }

            // Видео запрошено и ещё качается: аудио-ссылку сохраняем как
            // запасную, но MediaKind остаётся video — это маркер незавершённого
            // запроса, а повторное событие audio не должно включить ready раньше.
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

            // Видео запрошено, но аудио уже готово — падение видео не должно
            // отменять воспроизведение. MediaUrl в этом состоянии содержит
            // именно аудио-ссылку.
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

            // Другой вид ещё качается — это альтернатива, и окончательный
            // failed придёт своим событием, если она тоже не удастся.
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
