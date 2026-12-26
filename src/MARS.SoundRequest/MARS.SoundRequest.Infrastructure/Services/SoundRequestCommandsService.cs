using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Constants.SoundRequest;
using MARS.Shared.Kernel.Observability;
using MARS.SoundRequest.Application.Configuration;
using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Infrastructure.Services.SoundCloud;
using MARS.SoundRequest.Infrastructure.Services.Spotify;
using MARS.SoundRequest.Infrastructure.Services.YandexMusic;
using MARS.SoundRequest.Infrastructure.Services.YouTubeCache;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using BaseTrackInfo = MARS.SoundRequest.Domain.Entities.BaseTrackInfo;

namespace MARS.SoundRequest.Infrastructure.Services;

public class SoundRequestCommandsService(
    IYouTubeApi youTubeApi,
    IYouTubeMediaCache youTubeCache,
    SoundCloudResolver soundCloudResolver,
    YandexMusicResolver yandexMusicResolver,
    SpotifyResolver spotifyResolver,
    SoundRequestUserQueue queue,
    IDbContextFactory<MediaDbContext> dbFactory,
    MainPlayer mainPlayer,
    StateManager stateManager,
    SoundRequestNotifier notifier,
    IOptions<SoundRequestConfiguration> soundRequestOptions,
    IBusinessActivityLogger businessActivity,
    ILogger<SoundRequestCommandsService> logger
)
{
    public async Task<string> AddTrackAsync(
        string query,
        string requestedByTwitchId,
        CancellationToken cancellationToken = default,
        string? requestedByDisplayName = null
    )
    {
        var result = string.Empty;

        if (string.IsNullOrWhiteSpace(query) || string.IsNullOrWhiteSpace(requestedByTwitchId))
        {
            result = "Неверные параметры запроса";
            return result;
        }

        var playerState = await stateManager.GetStateAsync();

        if (playerState.State == PlaybackState.Stopped)
        {
            result = "Прием реквестов приостановлен - плеер остановлен";
            return result;
        }

        var normalizedQuery = NormalizeUrl(query);
        var isSoundCloudUrl = IsSoundCloudUrl(normalizedQuery);
        var isYandexMusicUrl = IsYandexMusicUrl(normalizedQuery);
        var isSpotifyUrl = SpotifyResolver.IsSpotifyUrl(normalizedQuery);
        var spotifyTrackId = isSpotifyUrl ? SpotifyResolver.ExtractTrackId(normalizedQuery) : null;
        var isSpotifyTrackLink = isSpotifyUrl && SpotifyResolver.IsTrackLink(normalizedQuery);
        var isYouTubeAllowed = IsPlatformAllowed("YouTube");
        var isSoundCloudAllowed = IsPlatformAllowed("SoundCloud");
        var isYandexMusicAllowed = IsPlatformAllowed("YandexMusic");
        var isSpotifyAllowed = IsSpotifyAllowed();

        if (!isYouTubeAllowed && !isSoundCloudAllowed && !isYandexMusicAllowed && !isSpotifyAllowed)
        {
            result = "SoundRequest отключен в конфигурации";
            return result;
        }

        // Ссылка на альбом/плейлист/артиста или нераспознанный URI Spotify.
        // Ссылка на трек с битым id проходит дальше и получает ошибку распознавания.
        if (isSpotifyUrl && !isSpotifyTrackLink)
        {
            result = isSpotifyAllowed
                ? "Поддерживаются только ссылки на отдельные треки Spotify"
                : "Spotify отключен в конфигурации SoundRequest";
            return result;
        }

        // Проверяем, является ли запрос URL
        BaseTrackInfo? info = null;
        if (Uri.TryCreate(normalizedQuery, UriKind.Absolute, out _))
        {
            var sourceTrackId = ExtractSourceTrackId(normalizedQuery);

            if (!string.IsNullOrWhiteSpace(sourceTrackId))
            {
                await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
                info = await db
                    .Tracks.AsNoTracking()
                    .FirstOrDefaultAsync(t => t.VideoId == sourceTrackId, cancellationToken);
            }

            if (info == null && (isSoundCloudUrl || isYandexMusicUrl))
            {
                await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
                if (Uri.TryCreate(normalizedQuery, UriKind.Absolute, out var trackUri))
                {
                    info = await db
                        .Tracks.AsNoTracking()
                        .FirstOrDefaultAsync(t => t.Url == trackUri, cancellationToken);
                }
            }

            if (info == null)
            {
                if (isSoundCloudUrl && isSoundCloudAllowed)
                {
                    info = await soundCloudResolver.ResolveTrackAsync(
                        normalizedQuery,
                        cancellationToken
                    );
                }
                else if (isYandexMusicUrl && isYandexMusicAllowed)
                {
                    info = await yandexMusicResolver.ResolveTrackAsync(
                        normalizedQuery,
                        cancellationToken
                    );
                }
                else if (isSpotifyUrl)
                {
                    if (isSpotifyAllowed && spotifyTrackId is not null)
                    {
                        info = await ResolveSpotifyTrackAsync(spotifyTrackId, cancellationToken);
                    }
                }
                else if (isYouTubeAllowed)
                {
                    info = await ResolveYouTubeVideoAsync(normalizedQuery, cancellationToken);
                }
            }
        }
        else
        {
            // Текстовый поиск идёт только в YouTube: SoundCloud разрешается по ссылке.
            if (isYouTubeAllowed && YouTubeVideoId.TryExtract(query, out _))
            {
                // Голый 11-символьный id — уже точный выбор. Текстовый поиск
                // здесь лишний и мог вернуть другое видео.
                info = await ResolveYouTubeVideoAsync(query, cancellationToken);
            }
            else if (isYouTubeAllowed)
            {
                info = await SearchYouTubeAsync(query, cancellationToken);
            }
        }

        if (info != null)
        {
            var maxDuration = TimeSpan.FromMinutes(12);
            if (info.Duration > maxDuration)
            {
                var durationMinutes = Math.Round(info.Duration.TotalMinutes, 1);
                result =
                    $"❌ Трек слишком длинный ({durationMinutes} мин). Максимальная длительность: 12 минут";
                return result;
            }

            // Кеш ставится после вставки трека: иначе событие готовности может
            // прийти раньше, чем трек появится в очереди, и потеряется. Пока
            // прогрева ещё не было, старая ссылка снята — мёртвый URL после
            // вытеснения не должен мелькнуть в оверлее.
            var isCacheableTrack = MediaCacheIdentity.TryGetCacheTarget(
                info,
                out _,
                out _,
                out var isAudioOnlyTrack
            );

            if (isCacheableTrack)
            {
                info.MediaUrl = null;
                info.CacheStatus = "queued";
            }

            var currentState = await stateManager.GetStateAsync();
            var hasCurrentQueueItemBefore = currentState.CurrentQueueItem != null;
            var queueCountBefore = await queue.GetQueueCountAsync();

            var requestedAt = DateTime.Now;
            var queueItem = await queue.AddToQueueAsync(
                info,
                requestedByTwitchId,
                requestedAt,
                requestedByDisplayName
            );

            if (queueItem != null)
            {
                await EnsureYouTubeCacheAsync(
                    info,
                    wantVideo: !isAudioOnlyTrack,
                    cancellationToken
                );
                ApplyTrackMedia(queueItem.Track, info);

                if (isCacheableTrack)
                {
                    await PersistTrackMediaAsync(queueItem.TrackId, info, cancellationToken);
                }

                youTubeCache.RequestReconcile();

                if (!hasCurrentQueueItemBefore && queueCountBefore == 0)
                {
                    await mainPlayer.PlayAsync(queueItem, cancellationToken);
                    await NotifyQueueChangedAsync();
                }
                else
                {
                    await NotifyQueueChangedAsync();
                }

                var duration = info.Duration;
                var durationText =
                    duration > TimeSpan.Zero
                        ? $"{(int)duration.TotalMinutes:D2}:{duration.Seconds:D2}"
                        : "??:??";

                var waitTime = await CalculateWaitTimeAsync(queueItem.QueueOrder);
                var waitTimeText = FormatWaitTime(waitTime);

                result = $"Добавлено: {info.Title} [{durationText}]{waitTimeText}";
                LogTrackQueued(queueItem, requestedByTwitchId);
            }
            else
            {
                result = "Не удалось добавить трек в очередь";
            }
        }
        else
        {
            if (isSoundCloudUrl)
            {
                result = isSoundCloudAllowed
                    ? "не удалось распознать трек SoundCloud по ссылке"
                    : "SoundCloud отключен в конфигурации SoundRequest";
            }
            else if (isYandexMusicUrl)
            {
                result = isYandexMusicAllowed
                    ? "не удалось распознать трек Яндекс.Музыки по ссылке"
                    : "Яндекс.Музыка отключена в конфигурации SoundRequest";
            }
            else if (isSpotifyUrl)
            {
                result = isSpotifyAllowed
                    ? "не удалось распознать трек Spotify по ссылке"
                    : "Spotify отключен в конфигурации SoundRequest";
            }
            else
            {
                result = isYouTubeAllowed
                    ? "не удалось распознать видео по ссылке"
                    : "YouTube отключен в конфигурации SoundRequest";
            }
        }

        return result;
    }

    public async Task<string> AddTrackAsync(
        BaseTrackInfo track,
        string requestedByTwitchId,
        CancellationToken cancellationToken = default,
        string? requestedByDisplayName = null
    )
    {
        var result = string.Empty;

        if (track == null || string.IsNullOrWhiteSpace(requestedByTwitchId))
        {
            result = "Неверные параметры запроса";
            return result;
        }

        var playerState = await stateManager.GetStateAsync();

        if (playerState.State == PlaybackState.Stopped)
        {
            result = "Прием реквестов приостановлен - плеер остановлен";
            return result;
        }

        var maxDuration = TimeSpan.FromMinutes(12);
        if (track.Duration > maxDuration)
        {
            var durationMinutes = Math.Round(track.Duration.TotalMinutes, 1);
            result =
                $"❌ Трек слишком длинный ({durationMinutes} мин). Максимальная длительность: 12 минут";
            return result;
        }

        var currentState = await stateManager.GetStateAsync();
        var hasCurrentQueueItemBefore = currentState.CurrentQueueItem != null;
        var queueCountBefore = await queue.GetQueueCountAsync();

        var requestedAt = DateTime.Now;
        var queueItem = await queue.AddToQueueAsync(
            track,
            requestedByTwitchId,
            requestedAt,
            requestedByDisplayName
        );

        if (queueItem != null)
        {
            if (!hasCurrentQueueItemBefore && queueCountBefore == 0)
            {
                await mainPlayer.PlayAsync(queueItem, cancellationToken);
                await NotifyQueueChangedAsync();
            }
            else
            {
                await NotifyQueueChangedAsync();
            }

            var duration = track.Duration;
            var durationText =
                duration > TimeSpan.Zero
                    ? $"{(int)duration.TotalMinutes:D2}:{duration.Seconds:D2}"
                    : "??:??";

            result = $"Добавлено: {track.Title} [{durationText}]";
            LogTrackQueued(queueItem, requestedByTwitchId);
        }
        else
        {
            result = "Не удалось добавить трек в очередь";
        }

        return result;
    }

    public async Task<string> AddPlaylistAsync(
        string playlistUrl,
        string requestedByTwitchId,
        int maxTracksToAdd = 10,
        CancellationToken cancellationToken = default,
        string? requestedByDisplayName = null
    )
    {
        string result;

        var normalizedPlaylistUrl = NormalizeUrl(playlistUrl);

        var playerState = await stateManager.GetStateAsync();

        if (playerState.State == PlaybackState.Stopped)
        {
            result = "Прием реквестов приостановлен - плеер остановлен";
            return result;
        }

        var isYouTubeAllowed = IsPlatformAllowed("YouTube");
        var isSoundCloudAllowed = IsPlatformAllowed("SoundCloud");
        var isYandexMusicAllowed = IsPlatformAllowed("YandexMusic");
        var isSpotifyAllowed = IsSpotifyAllowed();

        if (!isYouTubeAllowed && !isSoundCloudAllowed && !isYandexMusicAllowed && !isSpotifyAllowed)
        {
            return "SoundRequest отключен в конфигурации";
        }

        BaseTrackInfo[]? items = null;

        if (IsSoundCloudUrl(normalizedPlaylistUrl))
        {
            if (!isSoundCloudAllowed)
            {
                return "SoundCloud отключен в конфигурации SoundRequest";
            }

            items = await soundCloudResolver.ResolvePlaylistAsync(
                normalizedPlaylistUrl,
                cancellationToken
            );
        }
        else if (IsYandexMusicPlaylistUrl(normalizedPlaylistUrl))
        {
            if (!isYandexMusicAllowed)
            {
                return "Яндекс.Музыка отключена в конфигурации SoundRequest";
            }

            items = await yandexMusicResolver.ResolvePlaylistAsync(
                normalizedPlaylistUrl,
                cancellationToken
            );
        }
        else if (SpotifyResolver.IsSpotifyUrl(normalizedPlaylistUrl))
        {
            return isSpotifyAllowed
                ? "Плейлисты и альбомы Spotify не поддерживаются: используйте ссылку на отдельный трек"
                : "Spotify отключен в конфигурации SoundRequest";
        }
        else
        {
            if (!isYouTubeAllowed)
            {
                return "YouTube отключен в конфигурации SoundRequest";
            }

            if (IsYouTubeSingleVideoUrl(normalizedPlaylistUrl))
            {
                return "Ссылка ведёт на одно видео — используйте !sr, или укажите ссылку на плейлист.";
            }

            items = await ResolveYouTubePlaylistAsync(normalizedPlaylistUrl, cancellationToken);
        }

        if (items is { Length: > 0 })
        {
            var currentState = await stateManager.GetStateAsync();
            var hasCurrentQueueItemBefore = currentState.CurrentQueueItem != null;
            var queueCountBefore = await queue.GetQueueCountAsync();

            QueueItem? firstQueueItem = null;
            var maxDuration = TimeSpan.FromMinutes(12);
            var skippedTracksCount = 0;
            var addedTracks = 0;
            var effectiveMaxTracksToAdd = maxTracksToAdd > 0 ? maxTracksToAdd : int.MaxValue;
            var requestedAt = DateTime.Now;

            foreach (var info in items)
            {
                if (addedTracks >= effectiveMaxTracksToAdd)
                {
                    break;
                }

                if (info.Duration > maxDuration)
                {
                    skippedTracksCount++;
                    continue;
                }

                // Как и для одиночного трека: сначала вставка, затем Ensure.
                // Иначе мгновенное событие готовности теряется — трека в
                // очереди ещё нет, и listener его не найдёт.
                var isCacheableTrack = MediaCacheIdentity.TryGetCacheTarget(
                    info,
                    out _,
                    out _,
                    out _
                );

                if (isCacheableTrack)
                {
                    info.MediaUrl = null;
                    info.CacheStatus = "queued";
                }

                var queueItem = await queue.AddToQueueAsync(
                    info,
                    requestedByTwitchId,
                    requestedAt,
                    requestedByDisplayName
                );
                firstQueueItem ??= queueItem;
                addedTracks++;

                await EnsureYouTubeCacheAsync(info, wantVideo: false, cancellationToken);

                if (queueItem is not null)
                {
                    ApplyTrackMedia(queueItem.Track, info);

                    if (isCacheableTrack)
                    {
                        await PersistTrackMediaAsync(queueItem.TrackId, info, cancellationToken);
                    }
                }
            }

            if (!hasCurrentQueueItemBefore && queueCountBefore == 0 && firstQueueItem != null)
            {
                await mainPlayer.PlayAsync(firstQueueItem, cancellationToken);
                await NotifyQueueChangedAsync();
            }
            else
            {
                await NotifyQueueChangedAsync();
            }

            youTubeCache.RequestReconcile();

            var addedCount = addedTracks;
            result = $"Добавлено треков: {addedCount}";

            if (skippedTracksCount > 0)
            {
                result += $" (пропущено {skippedTracksCount} треков)";
            }

            if (maxTracksToAdd > 0 && items.Count(i => i.Duration <= maxDuration) > maxTracksToAdd)
            {
                result += $" (ограничено до {maxTracksToAdd} треков)";
            }

            if (addedTracks > 0)
            {
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "sound-request",
                        Action = "playlist-queued",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "user",
                        ActorId = requestedByTwitchId,
                        Platform = "Twitch",
                        SubjectType = "playlist",
                        Summary = $"добавил плейлист в очередь: треков {addedTracks}",
                    }
                );
            }
        }
        else
        {
            result = "Не удалось прочитать плейлист";
        }

        return result;
    }

    public async Task<string> GetCurrentSongAsync(CancellationToken cancellationToken = default)
    {
        string result;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var last = await db
            .Tracks.AsNoTracking()
            .OrderByDescending(t => t.LastTimePlays)
            .FirstOrDefaultAsync(cancellationToken);

        if (last != null)
        {
            result = $"Сейчас: {last.Title}";
        }
        else
        {
            result = "Нет информации о текущей песне";
        }

        return result;
    }

    public async Task<string> GetUserQueuePositionAsync(string twitchId)
    {
        var result = string.Empty;

        if (!string.IsNullOrWhiteSpace(twitchId))
        {
            var list = await queue.GetQueueAsync();
            var idx = list.FindIndex(qi => qi.RequestedByTwitchId == twitchId);

            result = idx >= 0 ? $"Ваша позиция в очереди: {idx + 1}" : "Вы не в очереди";
        }
        else
        {
            result = "Не удалось определить пользователя";
        }

        return result;
    }

    public async Task<string> CancelLastTrackAsync(
        string twitchId,
        CancellationToken cancellationToken = default
    )
    {
        string result;

        if (string.IsNullOrWhiteSpace(twitchId))
        {
            result = "Не удалось определить пользователя";
        }
        else
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

            var userQueueItemsQuery = db
                .QueueItems.AsNoTracking()
                .Include(qi => qi.Track)
                .Where(qi => qi.RequestedByTwitchId == twitchId && qi.QueueOrder >= 0)
                .AsQueryable();

            if (await userQueueItemsQuery.AnyAsync(cancellationToken))
            {
                var lastRequestedAt = await userQueueItemsQuery.MaxAsync(
                    qi => qi.RequestedAt,
                    cancellationToken
                );

                var itemsToCancel = await userQueueItemsQuery
                    .Where(qi => qi.RequestedAt == lastRequestedAt)
                    .OrderByDescending(qi => qi.QueueOrder)
                    .ToListAsync(cancellationToken);

                if (itemsToCancel is not { Count: 0 })
                {
                    foreach (var queueItem in itemsToCancel)
                    {
                        await queue.RemoveFromQueueAsync(queueItem.Id);
                    }

                    await NotifyQueueChangedAsync();
                    youTubeCache.RequestReconcile();

                    if (itemsToCancel is [{ Track: not null }])
                    {
                        result = $"Отменён трек: {itemsToCancel[0].Track?.Title ?? "Пусто"}";
                    }
                    else
                    {
                        result = $"Отменён плейлист из {itemsToCancel.Count} треков";
                    }

                    var isSingleTrack = itemsToCancel.Count == 1;
                    businessActivity.Log(
                        new BusinessActivity
                        {
                            Category = "sound-request",
                            Action = "track-cancelled",
                            Outcome = BusinessActivityOutcome.Succeeded,
                            ActorType = "user",
                            ActorId = twitchId,
                            Platform = "Twitch",
                            SubjectType = isSingleTrack ? "track" : "playlist",
                            SubjectId = isSingleTrack ? itemsToCancel[0].TrackId.ToString() : null,
                            Summary = isSingleTrack
                                ? "отменил последний трек"
                                : $"отменил последний плейлист из {itemsToCancel.Count} треков",
                        }
                    );
                }
                else
                {
                    result = "Нечего отменять";
                }
            }
            else
            {
                result = "Нечего отменять";
            }
        }

        return result;
    }

    public async Task<string> ClearQueueAsync(CancellationToken cancellationToken = default)
    {
        var result = "Очередь уже пуста";

        try
        {
            var queueCount = await queue.GetQueueCountAsync();

            if (queueCount > 0)
            {
                await stateManager.StopPlaybackAsync(notify: true);

                var removedCount = await queue.ClearQueueAsync();
                await NotifyQueueChangedAsync();
                youTubeCache.RequestReconcile();

                if (removedCount > 0)
                {
                    result = $"Очередь очищена, удалено треков: {removedCount}";
                    businessActivity.Log(
                        new BusinessActivity
                        {
                            Category = "sound-request",
                            Action = "queue-cleared",
                            Outcome = BusinessActivityOutcome.Succeeded,
                            ActorType = "system",
                            SubjectType = "queue",
                            Summary = $"очистил очередь: удалено треков {removedCount}",
                        }
                    );
                }
                else
                {
                    result = "Очередь уже пуста";
                }
            }
        }
        catch (Exception ex)
        {
            result = $"❌ Исключение: {ex.Message}";
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "sound-request",
                    Action = "queue-cleared",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "system",
                    SubjectType = "queue",
                    Level = BusinessActivityLevel.Error,
                    Summary = "не удалось очистить очередь",
                },
                ex
            );
        }

        return result;
    }

    public async Task<string> PlayQueueItemNowAsync(
        Guid queueItemId,
        CancellationToken cancellationToken = default
    )
    {
        var result = "❌ Ошибка при выполнении";

        if (queueItemId == Guid.Empty)
        {
            result = "❌ ID трека не может быть пустым";
        }
        else
        {
            try
            {
                await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
                var queueItem = await db
                    .QueueItems.AsNoTracking()
                    .Include(queueItem => queueItem.Track)
                    .FirstOrDefaultAsync(qi => qi.Id == queueItemId, cancellationToken);

                if (queueItem is null)
                {
                    result = "❌ Трек не найден в очереди";
                }
                else if (queueItem.QueueOrder == 0)
                {
                    result = "❌ Этот трек уже сейчас играет";
                }
                else
                {
                    var track = queueItem.Track;

                    if (track is null)
                    {
                        track = await db
                            .Tracks.AsNoTracking()
                            .FirstOrDefaultAsync(
                                trackItem => trackItem.Id == queueItem.TrackId,
                                cancellationToken
                            );
                    }

                    if (track is null)
                    {
                        result = "❌ Информация о треке недоступна";
                    }
                    else if (result == "❌ Ошибка при выполнении")
                    {
                        queueItem.Track = track;

                        var movedItem = await queue.MoveToFrontAndPlayAsync(queueItemId);

                        if (movedItem?.Track is not null)
                        {
                            await mainPlayer.PlayAsync(movedItem, cancellationToken);
                            await NotifyQueueChangedAsync();
                            youTubeCache.RequestReconcile();

                            result = $"▶️ Сейчас играет: {movedItem.Track!.Title}";
                            businessActivity.Log(
                                new BusinessActivity
                                {
                                    Category = "sound-request",
                                    Action = "track-play-now",
                                    Outcome = BusinessActivityOutcome.Succeeded,
                                    ActorType = "system",
                                    SubjectType = "track",
                                    SubjectId = movedItem.TrackId.ToString(),
                                    Summary = "запустил трек из очереди сейчас",
                                }
                            );
                        }
                        else
                        {
                            result = "❌ Не удалось запустить трек";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                result = $"❌ Исключение: {ex.Message}";
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "sound-request",
                        Action = "track-play-now",
                        Outcome = BusinessActivityOutcome.Failed,
                        ActorType = "system",
                        SubjectType = "track",
                        SubjectId = queueItemId.ToString(),
                        Level = BusinessActivityLevel.Error,
                        Summary = "не удалось запустить трек из очереди",
                    },
                    ex
                );
            }
        }

        return result;
    }

    public async Task<string> ReorderQueueItemAsync(
        Guid queueItemId,
        int newPosition,
        CancellationToken cancellationToken = default
    )
    {
        string result;

        if (queueItemId == Guid.Empty)
        {
            return "❌ ID элемента не может быть пустым";
        }

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var moved = await queue.MoveQueueItemToPositionAsync(
                queueItemId,
                newPosition,
                cancellationToken
            );
            if (moved is null)
            {
                result = "❌ Элемент не найден или позиция некорректна";
            }
            else
            {
                await NotifyQueueChangedAsync();
                youTubeCache.RequestReconcile();
                result = "✅ Позиция обновлена";
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            result = $"❌ Исключение: {ex.Message}";
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "sound-request",
                    Action = "queue-reordered",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "system",
                    SubjectType = "track",
                    SubjectId = queueItemId.ToString(),
                    Level = BusinessActivityLevel.Error,
                    Summary = "не удалось изменить позицию трека в очереди",
                },
                ex
            );
        }

        return result;
    }

    public async Task<string> StopPlaybackAsync(CancellationToken cancellationToken = default)
    {
        string result;

        try
        {
            await stateManager.StopPlaybackAsync(notify: true);
            await NotifyQueueChangedAsync();
            youTubeCache.RequestReconcile();
            result = "⏹ Воспроизведение остановлено";
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "sound-request",
                    Action = "playback-stopped",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "system",
                    SubjectType = "player",
                    Summary = "остановил воспроизведение",
                }
            );
        }
        catch (Exception ex)
        {
            result = $"❌ Исключение: {ex.Message}";
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "sound-request",
                    Action = "playback-stopped",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "system",
                    SubjectType = "player",
                    Level = BusinessActivityLevel.Error,
                    Summary = "не удалось остановить воспроизведение",
                },
                ex
            );
        }

        return result;
    }

    public async Task<string> ResumePlaybackAsync(CancellationToken cancellationToken = default)
    {
        string result;

        try
        {
            var currentState = await stateManager.GetStateAsync();

            if (currentState.State == PlaybackState.Paused)
            {
                await stateManager.SetPausedAsync(false, notify: true);
                result = "▶️ Воспроизведение возобновлено";
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "sound-request",
                        Action = "playback-resumed",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "system",
                        SubjectType = "player",
                        Summary = "возобновил воспроизведение",
                    }
                );
            }
            else if (currentState.State == PlaybackState.Stopped)
            {
                var queueList = await queue.GetQueueAsync();
                var first = queueList.FirstOrDefault(qi => qi.QueueOrder > 0);
                if (first != null)
                {
                    await mainPlayer.PlayAsync(first, cancellationToken);
                    await NotifyQueueChangedAsync();
                    result =
                        first.Track != null
                            ? $"▶️ Сейчас играет: {first.Track.Title}"
                            : "▶️ Воспроизведение запущено";
                    businessActivity.Log(
                        new BusinessActivity
                        {
                            Category = "sound-request",
                            Action = "playback-resumed",
                            Outcome = BusinessActivityOutcome.Succeeded,
                            ActorType = "system",
                            SubjectType = "player",
                            Summary = "возобновил воспроизведение из очереди",
                        }
                    );
                }
                else
                {
                    result = "Нет треков в очереди";
                }
            }
            else
            {
                result = "Уже воспроизводится";
            }
        }
        catch (Exception ex)
        {
            result = $"❌ Исключение: {ex.Message}";
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "sound-request",
                    Action = "playback-resumed",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "system",
                    SubjectType = "player",
                    Level = BusinessActivityLevel.Error,
                    Summary = "не удалось возобновить воспроизведение",
                },
                ex
            );
        }

        return result;
    }

    public async Task<string> PausePlaybackAsync(CancellationToken cancellationToken = default)
    {
        string result;

        try
        {
            var currentState = await stateManager.GetStateAsync();

            if (currentState.State != PlaybackState.Stopped)
            {
                var changed = currentState.State != PlaybackState.Paused;
                await stateManager.SetPausedAsync(true, notify: true);
                result = "⏸️ Воспроизведение остановлено";

                if (changed)
                {
                    businessActivity.Log(
                        new BusinessActivity
                        {
                            Category = "sound-request",
                            Action = "playback-paused",
                            Outcome = BusinessActivityOutcome.Succeeded,
                            ActorType = "system",
                            SubjectType = "player",
                            Summary = "поставил воспроизведение на паузу",
                        }
                    );
                }
            }
            else
            {
                result = "Нельзя поставить паузу если воспроизведение остановлено";
            }
        }
        catch (Exception ex)
        {
            result = $"❌ Исключение: {ex.Message}";
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "sound-request",
                    Action = "playback-paused",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "system",
                    SubjectType = "player",
                    Level = BusinessActivityLevel.Error,
                    Summary = "не удалось поставить воспроизведение на паузу",
                },
                ex
            );
        }

        return result;
    }

    private void LogTrackQueued(QueueItem queueItem, string requestedByTwitchId) =>
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "sound-request",
                Action = "track-queued",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "user",
                ActorId = requestedByTwitchId,
                Platform = "Twitch",
                SubjectType = "track",
                SubjectId = queueItem.TrackId.ToString(),
                Summary = "добавил трек в очередь",
            }
        );

    private async Task NotifyQueueChangedAsync()
    {
        var currentQueue = await queue.GetQueueAsync();
        await notifier.NotifyQueueChangedAsync(currentQueue);
    }

    private async Task<TimeSpan> CalculateWaitTimeAsync(int queueOrder)
    {
        var result = TimeSpan.Zero;

        if (queueOrder > 0)
        {
            var currentState = await stateManager.GetStateAsync();

            if (currentState is { State: PlaybackState.Playing, CurrentQueueItem.Track: not null })
            {
                var currentTrack = currentState.CurrentQueueItem.Track;
                var progress = currentState.CurrentTrackProgress.GetValueOrDefault();
                var remainingTicks = currentTrack.Duration.Ticks - progress.Ticks;

                if (remainingTicks > 0)
                {
                    result += TimeSpan.FromTicks(remainingTicks);
                }
            }

            var queueList = await queue.GetQueueAsync();
            var tracksBeforeCurrent = queueList.Where(qi =>
                qi.QueueOrder < queueOrder && qi.Track != null
            );

            foreach (var queueItem in tracksBeforeCurrent)
            {
                var track = queueItem.Track;

                if (track is not null && track.Duration > TimeSpan.Zero)
                {
                    result += track.Duration;
                }
            }
        }

        return result;
    }

    private static string FormatWaitTime(TimeSpan waitTime)
    {
        var result = string.Empty;

        if (waitTime > TimeSpan.Zero)
        {
            var totalMinutes = (int)waitTime.TotalMinutes;
            var seconds = waitTime.Seconds;

            if (totalMinutes < 1)
            {
                result = seconds > 0 ? $" через ~ {seconds} сек" : " (меньше секунды)";
            }
            else if (totalMinutes == 1)
            {
                result = seconds > 0 ? $" через ~ 1 мин {seconds} сек" : " через ~ минута";
            }
            else if (totalMinutes < 60)
            {
                result =
                    seconds > 0
                        ? $" через ~ {totalMinutes} мин {seconds} сек"
                        : $" через ~ {totalMinutes} мин";
            }
            else
            {
                var hours = totalMinutes / 60;
                var minutes = totalMinutes % 60;

                if (minutes > 0 && seconds > 0)
                {
                    result = $" через ~ {hours} ч {minutes} мин {seconds} сек";
                }
                else if (minutes > 0)
                {
                    result = $" через ~ {hours} ч {minutes} мин";
                }
                else if (seconds > 0)
                {
                    result = $" через ~ {hours} ч {seconds} сек";
                }
                else
                {
                    result = $" через ~ {hours} ч";
                }
            }
        }

        return result;
    }

    private static string NormalizeUrl(string url)
    {
        var result = url;

        if (!string.IsNullOrWhiteSpace(url))
        {
            var trimmedUrl = url.Trim();

            var hasScheme =
                trimmedUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || trimmedUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

            if (
                !hasScheme
                && trimmedUrl.Contains('.')
                && !trimmedUrl.Contains(' ')
                && (
                    trimmedUrl.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
                    || trimmedUrl.StartsWith("music.yandex.", StringComparison.OrdinalIgnoreCase)
                    || trimmedUrl.Contains("youtube.com", StringComparison.OrdinalIgnoreCase)
                    || trimmedUrl.Contains("youtu.be", StringComparison.OrdinalIgnoreCase)
                    || trimmedUrl.StartsWith("open.spotify.com", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                result = $"https://{trimmedUrl}";
            }
            else
            {
                result = trimmedUrl;
            }
        }

        return result;
    }

    private static bool IsSoundCloudUrl(string url)
    {
        var result = false;

        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            result =
                uri.Host.Contains("soundcloud.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Contains("snd.sc", StringComparison.OrdinalIgnoreCase);
        }

        return result;
    }

    /// <summary>
    /// YouTube-ссылка без непустого query-параметра <c>list</c> ведёт на одно видео,
    /// а не на плейлист: <c>playlist?list=...</c>, <c>watch?v=...&amp;list=...</c> и
    /// <c>music.youtube.com</c> разбираются дальше.
    /// </summary>
    private static bool IsYouTubeSingleVideoUrl(string url)
    {
        if (
            !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || !(
                uri.Host.Equals("youtube.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith(".youtube.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("youtu.be", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return false;
        }

        foreach (
            var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
        )
        {
            var separator = pair.IndexOf('=');
            var key = separator >= 0 ? pair[..separator] : pair;
            var value = separator >= 0 ? pair[(separator + 1)..] : string.Empty;

            if (
                key.Equals("list", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(value)
            )
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsYandexMusicUrl(string url) =>
        Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
        && (
            string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
        )
        && (
            uri.Host.Equals("music.yandex.ru", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("music.yandex.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("music.yandex.kz", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("music.yandex.by", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("music.yandex.ua", StringComparison.OrdinalIgnoreCase)
        );

    private static bool IsYandexMusicPlaylistUrl(string url)
    {
        if (!IsYandexMusicUrl(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        var path = uri.AbsolutePath;

        if (
            path.Contains("/playlists/", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith("/playlists", StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        if (path.StartsWith("/artist/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return path.StartsWith("/album/", StringComparison.OrdinalIgnoreCase)
            && !path.Contains("/track/", StringComparison.OrdinalIgnoreCase);
    }

    private string? ExtractSourceTrackId(string normalizedQuery)
    {
        string? result = null;

        if (IsSoundCloudUrl(normalizedQuery) && IsPlatformAllowed("SoundCloud"))
        {
            result = $"soundcloud:{normalizedQuery}";
        }
        else if (IsYandexMusicUrl(normalizedQuery) && IsPlatformAllowed("YandexMusic"))
        {
            result = $"yandexmusic:{normalizedQuery}";
        }
        else if (SpotifyResolver.IsSpotifyUrl(normalizedQuery) && IsSpotifyAllowed())
        {
            var spotifyTrackId = SpotifyResolver.ExtractTrackId(normalizedQuery);
            result = string.IsNullOrWhiteSpace(spotifyTrackId)
                ? null
                : string.Concat(MediaCacheIdentityConstants.SpotifyIdPrefix, spotifyTrackId);
        }
        else
        {
            result = YouTubeVideoId.TryExtract(normalizedQuery, out var videoId) ? videoId : null;
        }

        return result;
    }

    private static string? ExtractYouTubeVideoId(string? url)
    {
        return YouTubeVideoId.TryExtract(url, out var videoId) ? videoId : null;
    }

    private const int SearchResultLimit = 10;

    private async Task<BaseTrackInfo?> ResolveYouTubeVideoAsync(
        string url,
        CancellationToken cancellationToken
    )
    {
        BaseTrackInfo? result = null;

        try
        {
            var video = await youTubeApi.GetVideoAsync(url, cancellationToken);

            if (video is not null)
            {
                result = CreateTrackInfo(video);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось получить метаданные YouTube для {Url}", url);
        }

        return result;
    }

    private async Task<BaseTrackInfo?> SearchYouTubeAsync(
        string query,
        CancellationToken cancellationToken
    )
    {
        BaseTrackInfo? result = null;

        try
        {
            var videos = await youTubeApi.SearchVideosAsync(
                query,
                SearchResultLimit,
                cancellationToken
            );

            // Текущая семантика «лучшее совпадение»: один результат — он,
            // несколько — первый из выдачи.
            var best = videos.FirstOrDefault();
            result = best is null ? null : CreateTrackInfo(best);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось выполнить поиск YouTube по запросу {Query}", query);
        }

        return result;
    }

    /// <summary>
    /// Spotify даёт метаданные, звук играется с YouTube: трек получает
    /// <c>spotify:{id}</c> и ссылку на подобранное видео, чтобы работали
    /// дедупликация и обычный медиакеш.
    /// </summary>
    private async Task<BaseTrackInfo?> ResolveSpotifyTrackAsync(
        string trackId,
        CancellationToken cancellationToken
    )
    {
        BaseTrackInfo? result = null;

        try
        {
            var metadata = await spotifyResolver.ResolveTrackAsync(trackId, cancellationToken);

            if (metadata is not null)
            {
                var searchQuery =
                    metadata.Authors.Length > 0
                        ? $"{string.Join(", ", metadata.Authors)} - {metadata.TrackName}"
                        : metadata.TrackName;
                var videos = await youTubeApi.SearchVideosAsync(
                    searchQuery,
                    SearchResultLimit,
                    cancellationToken
                );
                var best = PickClosestByDuration(videos, metadata.Duration);

                if (best is not null)
                {
                    var youtubeTrack = CreateTrackInfo(best);
                    result = new BaseTrackInfo
                    {
                        Id = Guid.CreateVersion7(DateTime.Now),
                        VideoId = string.Concat(
                            MediaCacheIdentityConstants.SpotifyIdPrefix,
                            trackId
                        ),
                        TrackName = metadata.TrackName,
                        Authors = metadata.Authors,
                        // Прогресс и автоскип сверяются с реальным аудио.
                        Duration =
                            best.Duration is { } duration && duration > TimeSpan.Zero
                                ? duration
                                : metadata.Duration,
                        Url = youtubeTrack.Url,
                        ArtworkUrl = metadata.ArtworkUrl,
                        CreatedAt = DateTime.Now,
                    };
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось разрешить трек Spotify {TrackId}", trackId);
        }

        return result;
    }

    /// <summary>
    /// Видео с длительностью, ближайшей к оригиналу: первый результат поиска
    /// часто оказывается клипом или ремиксом. Без известной длительности —
    /// первый результат.
    /// </summary>
    private static YouTubeVideoInfo? PickClosestByDuration(
        IReadOnlyList<YouTubeVideoInfo> videos,
        TimeSpan target
    )
    {
        YouTubeVideoInfo? result = videos.FirstOrDefault();

        if (target > TimeSpan.Zero)
        {
            var timed = videos
                .Where(video => video.Duration is { } duration && duration > TimeSpan.Zero)
                .ToList();

            if (timed.Count > 0)
            {
                result = timed.MinBy(video =>
                    Math.Abs((video.Duration!.Value - target).TotalSeconds)
                );
            }
        }

        return result;
    }

    private async Task<BaseTrackInfo[]?> ResolveYouTubePlaylistAsync(
        string playlistUrl,
        CancellationToken cancellationToken
    )
    {
        BaseTrackInfo[]? result = null;

        try
        {
            var videos = await youTubeApi.GetPlaylistVideosAsync(playlistUrl, cancellationToken);
            result = [.. videos.Select(CreateTrackInfo)];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось получить плейлист YouTube {Url}", playlistUrl);
            result = [];
        }

        return result;
    }

    private static BaseTrackInfo CreateTrackInfo(YouTubeVideoInfo video)
    {
        var videoId = video.Id;

        if (
            string.IsNullOrWhiteSpace(videoId) && !YouTubeVideoId.TryExtract(video.Url, out videoId)
        )
        {
            videoId = string.Empty;
        }

        var canonicalUrl =
            !string.IsNullOrWhiteSpace(videoId)
            && YouTubeVideoId.Normalize(videoId) is { } normalized
                ? normalized
                : video.Url;

        return new BaseTrackInfo
        {
            Id = Guid.CreateVersion7(DateTime.Now),
            VideoId = string.IsNullOrWhiteSpace(videoId) ? null : videoId,
            TrackName = video.Title,
            Authors = string.IsNullOrWhiteSpace(video.Author) ? [] : [video.Author],
            Duration = video.Duration ?? TimeSpan.Zero,
            Url = new Uri(canonicalUrl),
            ArtworkUrl = Uri.TryCreate(video.ThumbnailUrl, UriKind.Absolute, out var artwork)
                ? artwork
                : null,
            CreatedAt = DateTime.Now,
        };
    }

    private async Task EnsureYouTubeCacheAsync(
        BaseTrackInfo track,
        bool wantVideo,
        CancellationToken cancellationToken
    )
    {
        if (
            !MediaCacheIdentity.TryGetCacheTarget(
                track,
                out var cacheKey,
                out var url,
                out var isAudioOnly
            )
        )
        {
            return;
        }

        try
        {
            var info = await youTubeCache.EnsureAsync(
                cacheKey,
                url,
                wantVideo && !isAudioOnly,
                cancellationToken
            );

            // Поля перезаписываются целиком, включая очистку: старый mediaUrl
            // после вытеснения — мёртвая ссылка, и клиент не должен её увидеть.
            track.MediaUrl = string.IsNullOrWhiteSpace(info.MediaUrl) ? null : info.MediaUrl;

            if (!string.IsNullOrWhiteSpace(info.MediaKind))
            {
                track.MediaKind = info.MediaKind;
            }
            else if ((wantVideo && !isAudioOnly) || info.VideoStatus is not ("none" or ""))
            {
                // Пока видео качается, MediaKind показывает, какой вид запрошен:
                // иначе событие готовности аудио нельзя отличить от видеорежима.
                track.MediaKind = "video";
            }
            else
            {
                track.MediaKind = "audio";
            }

            track.CacheStatus = string.IsNullOrWhiteSpace(info.Status) ? "failed" : info.Status;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Запрос трека остаётся успешным: очередь важнее кеша, но состояние
            // явно помечается, чтобы клиент не ждал данные, которых не будет.
            logger.LogError(
                ex,
                "Не удалось поставить кеш медиа для {CacheKey} ({Url})",
                cacheKey,
                url
            );
            track.MediaUrl = null;
            track.MediaKind = null;
            track.CacheStatus = "failed";
        }
    }

    /// <summary>
    /// Переносит поля кеша в объект трека, который уже лежит в
    /// <c>QueueItem</c>. Ensure мутирует исходный <c>info</c>; без этого
    /// переиспользованный из БД трек уехал бы в старт со старыми полями.
    /// </summary>
    private static void ApplyTrackMedia(BaseTrackInfo? target, BaseTrackInfo source)
    {
        if (target is null)
        {
            return;
        }

        target.MediaUrl = source.MediaUrl;
        target.MediaKind = source.MediaKind;
        target.CacheStatus = source.CacheStatus;
        target.UpdatedAt = DateTime.Now;
    }

    /// <summary>
    /// Переносит поля кеша в сохранённый трек после <see cref="EnsureYouTubeCacheAsync"/>.
    /// Готовность могла прийти событием раньше сохранения: тогда более свежий
    /// <c>ready</c> не затирается ответом <c>queued</c>.
    /// </summary>
    private async Task PersistTrackMediaAsync(
        Guid trackId,
        BaseTrackInfo source,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.Tracks.FirstOrDefaultAsync(
            track => track.Id == trackId,
            cancellationToken
        );

        if (entity is null || string.Equals(entity.CacheStatus, "ready", StringComparison.Ordinal))
        {
            return;
        }

        entity.MediaUrl = source.MediaUrl;
        entity.MediaKind = source.MediaKind;

        if (!string.IsNullOrWhiteSpace(source.CacheStatus))
        {
            entity.CacheStatus = source.CacheStatus;
        }

        entity.UpdatedAt = DateTime.Now;

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Без реквизитов приложения Spotify платформа считается отключённой.</summary>
    private bool IsSpotifyAllowed() => IsPlatformAllowed("Spotify") && spotifyResolver.IsConfigured;

    private bool IsPlatformAllowed(string platformName)
    {
        var result = false;
        var enabledPlatforms = soundRequestOptions.Value.EnabledPlatforms;

        if (enabledPlatforms.Length > 0)
        {
            foreach (var enabledPlatform in enabledPlatforms)
            {
                if (enabledPlatform.Trim().Equals(platformName, StringComparison.OrdinalIgnoreCase))
                {
                    result = true;
                    break;
                }
            }
        }

        return result;
    }
}
