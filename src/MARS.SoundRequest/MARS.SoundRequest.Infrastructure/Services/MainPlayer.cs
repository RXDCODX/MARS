using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.MediaStorage;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Kernel.Observability;
using MARS.SoundRequest.Application.Configuration;
using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Application.Ports;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Configuration.Spotify;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Infrastructure.Services.Spotify;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using BaseTrackInfo = MARS.SoundRequest.Domain.Entities.BaseTrackInfo;

namespace MARS.SoundRequest.Infrastructure.Services;

public class MainPlayer(
    StateManager stateManager,
    SoundRequestNotifier notifier,
    TrackEventRelay trackEventRelay,
    SoundRequestUserQueue queue,
    IDbContextFactory<MediaDbContext> dbFactory,
    IHostApplicationLifetime lifetime,
    SpotifyPlaybackService spotifyPlaybackService,
    IMarsSchemaReady<MediaDbContext> schemaReady,
    IOptions<SoundRequestConfiguration> soundRequestOptions,
    IOptions<SpotifySoundRequestConfiguration> spotifyOptions,
    IBusinessActivityLogger businessActivity,
    ILogger<MainPlayer> logger,
    IMarsGrpcClient? grpcClient = null
) : IPlayerController, IHostedService, IDisposable
{
    private const int MaxHistoryEntries = 1000;
    private readonly CancellationToken _cancellationToken = lifetime.ApplicationStopping;
    private readonly IMarsGrpcClient? _grpcClient = grpcClient;
    private readonly IMarsSchemaReady<MediaDbContext> _schemaReady = schemaReady;
    private readonly SoundRequestConfiguration _soundRequestConfiguration =
        soundRequestOptions.Value;
    private readonly SpotifySoundRequestConfiguration _spotifyConfiguration = spotifyOptions.Value;
    private readonly SemaphoreSlim _spotifyMonitorTransitionLock = new(1, 1);
    private Task? _spotifyMonitorTask;
    private Guid? _lastSpotifyCompletedQueueItemId;
    private DateTime _lastSpotifyTrackPlayIssuedAtUtc = DateTime.UnixEpoch;
    private bool _disposed;

    #region IHostedService

    async Task IHostedService.StartAsync(CancellationToken cancellationToken)
    {
        // Аудит (runtime-проверка compose): MainPlayer читал media.SoundRequestRootState раньше,
        // чем MarsSchemaMigrationHostedService применял миграции, и сервис падал
        // с 42P01. Дожидаемся готовности схемы своей БД.
        await _schemaReady.WaitAsync(cancellationToken);

        await stateManager.InitializeAsync();

        // Подписываемся на изменения состояния для рассылки подписчикам gRPC
        stateManager.StateChanged += async (state, excludeSubscriberId) =>
        {
            await notifier.NotifyPlayerStateChangedAsync(state, excludeSubscriberId);
        };

        // Relay track lifecycle events reported by the player page
        trackEventRelay.OnEnded += TrackEventRelayOnEnded;
        trackEventRelay.OnStarted += TrackEventRelayOnStarted;
        trackEventRelay.OnError += TrackEventRelayOnError;

        logger.LogInformation("MainPlayer started");

        if (await IsSpotifyModeAsync(_cancellationToken))
        {
            _spotifyMonitorTask = Task.Run(
                () => MonitorSpotifyPlaybackAsync(_cancellationToken),
                _cancellationToken
            );
        }
    }

    async Task IHostedService.StopAsync(CancellationToken cancellationToken)
    {
        if (_spotifyMonitorTask != null)
        {
            try
            {
                await _spotifyMonitorTask;
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Spotify playback monitor stopped with exception");
            }
        }

        logger.LogInformation("MainPlayer stopped");
    }

    #endregion

    #region Track Event Handlers

    private async Task TrackEventRelayOnEnded(BaseTrackInfo arg)
    {
        logger.LogInformation(
            "[player event] Трек завершил воспроизведение: {TrackName} (ID: {TrackId})",
            arg.TrackName,
            arg.Id
        );

        await OnTrackEndedAsync(arg);
    }

    private async Task TrackEventRelayOnStarted(BaseTrackInfo arg)
    {
        logger.LogInformation(
            "[player event] Трек начал воспроизведение: {TrackName} (ID: {TrackId})",
            arg.TrackName,
            arg.Id
        );

        // Кеш догружается в фоне: старт воспроизведения не должен ждать yt-dlp.
        _ = WarmYouTubeCacheAsync(arg);

        await OnTrackStartedAsync(arg);
    }

    private async Task TrackEventRelayOnError(BaseTrackInfo arg)
    {
        logger.LogError(
            "[player event] Получена ошибка воспроизведения трека: {TrackName} (ID: {TrackId})",
            arg.TrackName,
            arg.Id
        );

        await OnTrackErrorAsync(arg);
    }

    #endregion

    #region IPlayerController

    public async Task PlayAsync(QueueItem queueItem, CancellationToken _)
    {
        try
        {
            // После рестарта MediaStorage в БД остаются старые mediaUrl и ready,
            // а RAM-кеш пуст. Сверяем кеш до публикации состояния: иначе плеер
            // получит 404 по мёртвой ссылке и молча пропустит трек.
            await EnsureYouTubeCacheBeforePlaybackAsync(queueItem, _cancellationToken);

            logger.LogInformation(
                "Начинаем воспроизведение трека: {TrackName}, URL: {Url}",
                queueItem.Track!.TrackName,
                queueItem.Track.Url
            );

            await stateManager.StartPlayingAsync(queueItem, notify: true);

            if (
                await IsSpotifyModeAsync(_cancellationToken)
                && spotifyPlaybackService.IsConfigured()
            )
            {
                var started = await spotifyPlaybackService.PlayTrackAsync(
                    queueItem.Track,
                    _cancellationToken
                );
                if (!started)
                {
                    throw new InvalidOperationException(
                        "Не удалось запустить трек в Spotify клиенте"
                    );
                }

                _lastSpotifyTrackPlayIssuedAtUtc = DateTime.Now;
            }

            await UpdateQueueItemLastPlayedAsync(queueItem);

            logger.LogInformation("Трек успешно запущен: {TrackName}", queueItem.Track.TrackName);
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "sound-request",
                    Action = "track-played",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "system",
                    SubjectType = "track",
                    SubjectId = queueItem.TrackId.ToString(),
                    Summary = "запустил трек",
                }
            );
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка при воспроизведении трека: {TrackName}",
                queueItem.Track!.TrackName
            );
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "sound-request",
                    Action = "track-played",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "system",
                    SubjectType = "track",
                    SubjectId = queueItem.TrackId.ToString(),
                    Level = BusinessActivityLevel.Error,
                    Summary = "не удалось запустить трек",
                },
                ex
            );
            await TrackEventRelayOnError(queueItem.Track);
        }
    }

    public async Task PauseAsync(CancellationToken ct)
    {
        if (await IsSpotifyModeAsync(ct) && spotifyPlaybackService.IsConfigured())
        {
            await spotifyPlaybackService.PauseAsync(ct);
        }

        await stateManager.SetPausedAsync(true, notify: true);
    }

    public async Task ResumeAsync(CancellationToken ct)
    {
        if (await IsSpotifyModeAsync(ct) && spotifyPlaybackService.IsConfigured())
        {
            await spotifyPlaybackService.ResumeAsync(ct);
        }

        await stateManager.SetPausedAsync(false, notify: true);
    }

    public async Task StopAsync(CancellationToken ct)
    {
        if (await IsSpotifyModeAsync(ct) && spotifyPlaybackService.IsConfigured())
        {
            await spotifyPlaybackService.StopAsync(ct);
        }

        await stateManager.StopPlaybackAsync(notify: true);
    }

    public async Task SkipAsync(CancellationToken ct)
    {
        var currentState = await stateManager.GetStateAsync();
        var currentTrack = currentState.CurrentQueueItem?.Track;

        if (currentTrack != null)
        {
            logger.LogInformation("Пропуск текущего трека: {TrackName}", currentTrack.TrackName);
        }

        await PlayNextFromQueueAsync();

        if (currentTrack != null)
        {
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "sound-request",
                    Action = "track-skipped",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "system",
                    SubjectType = "track",
                    SubjectId = currentTrack.Id.ToString(),
                    Summary = "пропустил текущий трек",
                }
            );
        }
    }

    public async Task SetVolumeAsync(float volume, CancellationToken ct)
    {
        if (await IsSpotifyModeAsync(ct) && spotifyPlaybackService.IsConfigured())
        {
            await spotifyPlaybackService.SetVolumeAsync((int)Math.Clamp(volume, 0f, 100f), ct);
        }

        await stateManager.SetVolumeAsync(volume, notify: true);
    }

    public async Task MuteAsync(CancellationToken ct)
    {
        if (await IsSpotifyModeAsync(ct) && spotifyPlaybackService.IsConfigured())
        {
            await spotifyPlaybackService.SetVolumeAsync(0, ct);
        }

        await stateManager.SetMutedAsync(true, notify: true);
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "sound-request",
                Action = "player-muted",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "system",
                SubjectType = "player",
                Summary = "заглушил плеер",
            }
        );
    }

    public async Task UnmuteAsync(CancellationToken ct)
    {
        if (await IsSpotifyModeAsync(ct) && spotifyPlaybackService.IsConfigured())
        {
            var state = await stateManager.GetStateAsync();
            await spotifyPlaybackService.SetVolumeAsync(
                (int)Math.Clamp(state.Volume, 0f, 100f),
                ct
            );
        }

        await stateManager.SetMutedAsync(false, notify: true);
        businessActivity.Log(
            new BusinessActivity
            {
                Category = "sound-request",
                Action = "player-unmuted",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "system",
                SubjectType = "player",
                Summary = "снял глушение с плеера",
            }
        );
    }

    public async Task SetVideoDisplayAsync(VideoDisplay videoDisplay, CancellationToken ct)
    {
        await stateManager.SetVideoDisplayAsync(videoDisplay, notify: true);
    }

    public PlayerState GetState()
    {
        return stateManager.GetState();
    }

    #endregion

    #region Queue Management

    public async Task PlayNextFromQueueAsync()
    {
        var currentQueueItem = await queue.ShiftQueueAndGetCurrentAsync();

        if (currentQueueItem != null)
        {
            logger.LogInformation(
                "Начинаем воспроизведение трека: {TrackName}",
                currentQueueItem.Track!.TrackName
            );

            await CleanupOldHistoryAsync();
            await PlayAsync(currentQueueItem, _cancellationToken);
            await NotifyQueueChangedAsync();
        }
        else
        {
            logger.LogInformation("Очередь пуста - переводим плеер в состояние ожидания");
            await stateManager.SetCurrentQueueItemAsync(null, notify: true);
        }
    }

    public async Task PlayPreviousFromHistoryAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync(_cancellationToken);

        var previousQueueItem = await db
            .QueueItems.AsNoTracking()
            .Include(qi => qi.Track)
            .Where(qi => qi.QueueOrder == -1)
            .FirstOrDefaultAsync(_cancellationToken);

        if (previousQueueItem != null)
        {
            previousQueueItem.QueueOrder = 0;

            try
            {
                await db.QueueItems.ExecuteUpdateAsync(
                    e => e.SetProperty(t => t.QueueOrder, t => t.QueueOrder + 1),
                    cancellationToken: _cancellationToken
                );
            }
            catch (InvalidOperationException)
            {
                var queueItems = await db.QueueItems.ToListAsync(
                    cancellationToken: _cancellationToken
                );
                foreach (var queueItem in queueItems)
                {
                    queueItem.QueueOrder += 1;
                }
                await db.SaveChangesAsync(_cancellationToken);
            }

            await PlayAsync(previousQueueItem, _cancellationToken);
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "sound-request",
                    Action = "track-previous",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "system",
                    SubjectType = "track",
                    SubjectId = previousQueueItem.TrackId.ToString(),
                    Summary = "включил предыдущий трек из истории",
                }
            );
        }
        else
        {
            logger.LogWarning("Не найден трек в истории для воспроизведения");
        }
    }

    public async Task EnsureCurrentQueueItemLoadedAsync()
    {
        var currentState = await stateManager.GetStateAsync();

        if (currentState.CurrentQueueItem == null)
        {
            var currentQueueItem = await queue.GetCurrentQueueItemAsync();

            if (currentQueueItem != null)
            {
                await stateManager.SetCurrentQueueItemAsync(currentQueueItem, notify: true);
            }
        }
    }

    /// <summary>
    /// Кнопка «играть».
    ///
    /// На паузе снимает паузу с того же трека. В остальных случаях запускает
    /// текущий трек, а не продвигает очередь: только что добавленный трек стоит
    /// в очереди под порядком 0, и сдвиг отправлял его в историю — нажатие на
    /// play не давало звука, а трек молча пропадал из очереди. Если текущего
    /// трека вовсе нет, остаётся взять следующий из очереди.
    /// </summary>
    public async Task PlayAsync()
    {
        var state = GetState();

        if (state.State == PlaybackState.Paused)
        {
            await ResumeAsync(_cancellationToken);
        }
        else
        {
            await EnsureCurrentQueueItemLoadedAsync();

            var currentQueueItem = GetState().CurrentQueueItem;

            if (currentQueueItem is not null)
            {
                await PlayAsync(currentQueueItem, _cancellationToken);
            }
            else
            {
                await PlayNextFromQueueAsync();
            }
        }
    }

    public async Task TogglePlayPauseAsync()
    {
        var state = GetState();

        if (state.State == PlaybackState.Paused)
        {
            await PlayAsync();
        }
        else
        {
            await PauseAsync(_cancellationToken);
        }
    }

    public async Task<List<QueueItem>> GetQueueAsync()
    {
        return await queue.GetQueueAsync();
    }

    /// <summary>
    /// Перечитывает текущий элемент очереди из БД и публикует обновлённое
    /// состояние. Нужен, когда поля кеша трека изменились вне плеера (событие
    /// готовности MediaStorage): оверлей читает трек из <c>PlayerStateChange</c>,
    /// а не из <c>QueueChanged</c>, и без повторной публикации ждал бы mediaUrl
    /// до следующего переключения трека.
    /// </summary>
    public async Task RefreshCurrentQueueItemAsync()
    {
        var state = await stateManager.GetStateAsync();

        if (state.CurrentQueueItemId is not { } currentQueueItemId)
        {
            return;
        }

        var freshQueueItem = await queue.GetQueueItemByIdAsync(currentQueueItemId);

        if (freshQueueItem is null)
        {
            return;
        }

        await stateManager.ReplaceCurrentQueueItemAsync(freshQueueItem, notify: true);
    }

    public async Task PlayQueueItemAsync(Guid queueItemId)
    {
        var queueItem = await queue.GetQueueItemByIdAsync(queueItemId);

        if (queueItem != null)
        {
            if (queueItem.QueueOrder != 0)
            {
                var movedQueueItem = await queue.MoveToFrontAndPlayAsync(queueItemId);

                if (movedQueueItem != null)
                {
                    await PlayAsync(movedQueueItem, _cancellationToken);
                }
            }

            await NotifyQueueChangedAsync();
        }
    }

    public async Task RemoveQueueItemAsync(Guid queueItemId)
    {
        await queue.RemoveFromQueueAsync(queueItemId);
    }

    public async Task<List<BaseTrackInfo>> GetHistoryAsync(int count = 20)
    {
        await using var db = await dbFactory.CreateDbContextAsync(_cancellationToken);

        var historyItems = await db
            .QueueItems.AsNoTracking()
            .Include(qi => qi.Track)
            .Where(qi => qi.QueueOrder < 0)
            .OrderByDescending(qi => qi.QueueOrder)
            .Take(count)
            .ToListAsync(_cancellationToken);

        return historyItems.Where(qi => qi.Track != null).Select(qi => qi.Track!).ToList();
    }

    public async Task<List<QueueItem>> GetHistoryQueueItemsAsync(int count = 20)
    {
        await using var db = await dbFactory.CreateDbContextAsync(_cancellationToken);

        return await db
            .QueueItems.AsNoTracking()
            .Include(qi => qi.Track)
            .Where(qi => qi.QueueOrder < 0)
            .OrderByDescending(qi => qi.QueueOrder)
            .Take(count)
            .ToListAsync(_cancellationToken);
    }

    private async Task NotifyQueueChangedAsync()
    {
        var currentQueue = await queue.GetQueueAsync();
        await notifier.NotifyQueueChangedAsync(currentQueue);
    }

    private async Task CleanupOldHistoryAsync()
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(_cancellationToken);

            var historyQuery = db.QueueItems.Where(qi =>
                qi.QueueOrder < 0 && !db.PlayerStates.Any(ps => ps.CurrentQueueItemId == qi.Id)
            );

            var historyCount = await historyQuery.CountAsync(_cancellationToken);
            var historyToDeleteCount = Math.Max(0, historyCount - MaxHistoryEntries);

            if (historyToDeleteCount > 0)
            {
                try
                {
                    await historyQuery
                        .OrderBy(qi => qi.QueueOrder)
                        .Take(historyToDeleteCount)
                        .ExecuteDeleteAsync(_cancellationToken);
                }
                catch (InvalidOperationException)
                {
                    var oldHistoryItems = await historyQuery
                        .OrderBy(qi => qi.QueueOrder)
                        .Take(historyToDeleteCount)
                        .ToListAsync(_cancellationToken);

                    if (oldHistoryItems.Count > 0)
                    {
                        db.QueueItems.RemoveRange(oldHistoryItems);
                        await db.SaveChangesAsync(_cancellationToken);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при очистке истории");
        }
    }

    #endregion

    #region Track Events

    public async Task OnTrackEndedAsync(BaseTrackInfo track)
    {
        var currentState = await stateManager.GetStateAsync();
        var currentTrackId = currentState.CurrentQueueItem?.Track?.Id;
        var isEndedForCurrentTrack = currentTrackId.HasValue && currentTrackId.Value == track.Id;

        if (isEndedForCurrentTrack && currentState.State != PlaybackState.Stopped)
        {
            await using var db = await dbFactory.CreateDbContextAsync(_cancellationToken);
            var hasNextTracks = await db
                .QueueItems.AsNoTracking()
                .AnyAsync(qi => qi.QueueOrder > 0, _cancellationToken);

            if (!hasNextTracks)
            {
                await queue.ShiftQueueAndGetCurrentAsync();
                await CleanupOldHistoryAsync();
                await stateManager.SetCurrentQueueItemAsync(null, notify: true);
                await NotifyQueueChangedAsync();
            }
            else
            {
                await PlayNextFromQueueAsync();
            }
        }
    }

    public async Task OnTrackStartedAsync(BaseTrackInfo track)
    {
        await stateManager.NotifyStateChangedAsync();
    }

    public async Task OnTrackErrorAsync(BaseTrackInfo track)
    {
        logger.LogError(
            "Ошибка воспроизведения трека: {TrackName} (ID: {TrackId})",
            track.TrackName,
            track.Id
        );

        await using var db = await dbFactory.CreateDbContextAsync(_cancellationToken);
        var hasNextTracks = await db
            .QueueItems.AsNoTracking()
            .AnyAsync(qi => qi.QueueOrder > 0, _cancellationToken);

        if (!hasNextTracks)
        {
            await stateManager.SetCurrentQueueItemAsync(null, notify: true);
        }
        else
        {
            await PlayNextFromQueueAsync();
        }
    }

    /// <summary>
    /// Сверяет RAM-кеш перед стартом YouTube-трека. Ответ применяется к
    /// <paramref name="queueItem"/> до публикации состояния и записывается в БД:
    /// при неготовом кеше старая ссылка снимается, чтобы клиент не начал
    /// загрузку мёртвого URL после рестарта MediaStorage.
    /// </summary>
    private async Task EnsureYouTubeCacheBeforePlaybackAsync(
        QueueItem queueItem,
        CancellationToken cancellationToken
    )
    {
        var track = queueItem.Track;

        if (track is null || _grpcClient is null || !TryGetYouTubeVideoId(track, out var videoId))
        {
            return;
        }

        try
        {
            var url = string.Concat(YouTubeVideoId.WatchBaseUrl, videoId);
            var info = await _grpcClient.MediaStorage.EnsureYouTubeCacheAsync(
                videoId,
                url,
                wantVideo: true,
                cancellationToken
            );

            ApplyCacheInfo(track, info, preserveReady: false);
            await PersistTrackMediaFieldsAsync(track, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Сеть до MediaStorage не должна отменять уже принятый трек. Само
            // состояние кеша остаётся прежним: исходный YouTube-URL клиент не
            // получит, а повторная попытка прогрева идёт по событию Started.
            logger.LogWarning(
                ex,
                "Не удалось сверить YouTube-кеш перед стартом трека {TrackName} (ID: {TrackId})",
                track.TrackName,
                track.Id
            );
        }
    }

    /// <summary>
    /// Догружает видео в RAM-кеш при старте трека, чтобы оверлей мог включить
    /// видеорежим. Ошибки только логируются: воспроизведение уже идёт.
    /// </summary>
    private async Task WarmYouTubeCacheAsync(BaseTrackInfo track)
    {
        if (_grpcClient is null || !TryGetYouTubeVideoId(track, out var videoId))
        {
            return;
        }

        try
        {
            var url = string.Concat(YouTubeVideoId.WatchBaseUrl, videoId);
            var info = await _grpcClient.MediaStorage.EnsureYouTubeCacheAsync(
                videoId,
                url,
                wantVideo: true,
                _cancellationToken
            );

            await using var db = await dbFactory.CreateDbContextAsync(_cancellationToken);
            var entity = await db.Tracks.FirstOrDefaultAsync(
                candidate => candidate.Id == track.Id,
                _cancellationToken
            );

            if (entity is null || !ApplyCacheInfo(entity, info, preserveReady: true))
            {
                return;
            }

            await db.SaveChangesAsync(_cancellationToken);
        }
        catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
        {
            // Штатная остановка хоста.
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Не удалось догрузить YouTube-кеш при старте трека {TrackName} (ID: {TrackId})",
                track.TrackName,
                track.Id
            );
        }
    }

    /// <summary>
    /// Переносит ответ MediaStorage в трек. <paramref name="preserveReady"/>
    /// защищает прогретый трек от понижения: событие Started приходит после
    /// старта, и ответ <c>queued</c> не должен затирать готовый <c>ready</c>.
    /// Возвращает <c>true</c>, если поля изменились.
    /// </summary>
    private static bool ApplyCacheInfo(
        BaseTrackInfo track,
        YouTubeCacheInfo info,
        bool preserveReady
    )
    {
        var nextStatus = NormalizeCacheStatus(info.Status);
        var currentStatus = NormalizeCacheStatus(track.CacheStatus);
        var currentUrl = string.IsNullOrWhiteSpace(track.MediaUrl) ? null : track.MediaUrl;

        if (
            preserveReady
            && currentStatus == "ready"
            && currentUrl is not null
            && nextStatus is not ("ready" or "failed")
        )
        {
            return false;
        }

        var mediaUrl = string.IsNullOrWhiteSpace(info.MediaUrl) ? null : info.MediaUrl;
        var mediaKind = ResolveMediaKind(info);
        var cacheStatus = nextStatus.Length == 0 ? "failed" : nextStatus;

        var changed =
            !string.Equals(track.MediaUrl, mediaUrl, StringComparison.Ordinal)
            || !string.Equals(track.MediaKind, mediaKind, StringComparison.Ordinal)
            || !string.Equals(track.CacheStatus, cacheStatus, StringComparison.Ordinal);

        track.MediaUrl = mediaUrl;
        track.MediaKind = mediaKind;
        track.CacheStatus = cacheStatus;

        if (changed)
        {
            track.UpdatedAt = DateTime.Now;
        }

        return changed;
    }

    private static string ResolveMediaKind(YouTubeCacheInfo info)
    {
        if (!string.IsNullOrWhiteSpace(info.MediaKind))
        {
            return info.MediaKind;
        }

        return info.VideoStatus is not ("none" or "") ? "video" : "audio";
    }

    private static string NormalizeCacheStatus(string? status) =>
        status?.Trim().ToLowerInvariant() ?? string.Empty;

    /// <summary>Сохраняет поля кеша трека, не трогая остальные колонки.</summary>
    private async Task PersistTrackMediaFieldsAsync(
        BaseTrackInfo track,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.Tracks.FirstOrDefaultAsync(
            candidate => candidate.Id == track.Id,
            cancellationToken
        );

        if (entity is null)
        {
            return;
        }

        entity.MediaUrl = track.MediaUrl;
        entity.MediaKind = track.MediaKind;
        entity.CacheStatus = track.CacheStatus;
        entity.UpdatedAt = DateTime.Now;

        await db.SaveChangesAsync(cancellationToken);
    }

    private static bool TryGetYouTubeVideoId(BaseTrackInfo track, out string videoId)
    {
        videoId = string.Empty;

        return (
                !string.IsNullOrWhiteSpace(track.VideoId)
                && YouTubeVideoId.TryExtract(track.VideoId, out videoId)
            ) || YouTubeVideoId.TryExtract(track.Url?.ToString(), out videoId);
    }

    #endregion

    #region Spotify Monitoring

    private async Task MonitorSpotifyPlaybackAsync(CancellationToken ct)
    {
        var pollingInterval = Math.Max(750, _spotifyConfiguration.PollingIntervalMs);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (spotifyPlaybackService.IsConfigured())
                {
                    await HandleSpotifyPlaybackTickAsync(ct);
                }
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Ошибка Spotify playback monitor tick");
            }

            try
            {
                await Task.Delay(pollingInterval, ct);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }

    private async Task HandleSpotifyPlaybackTickAsync(CancellationToken ct)
    {
        var state = await stateManager.GetStateAsync();
        var currentQueueItem = state.CurrentQueueItem;

        if (
            state.State == PlaybackState.Playing
            && currentQueueItem?.Track != null
            && spotifyPlaybackService.IsSpotifyTrack(currentQueueItem.Track)
        )
        {
            var playback = await spotifyPlaybackService.GetCurrentPlaybackAsync(ct);

            if (playback != null)
            {
                await stateManager.UpdateCurrentTrackProgressAsync(
                    TimeSpan.FromMilliseconds(Math.Max(0, playback.ProgressMs)),
                    notify: false
                );

                var expectedTrackId = spotifyPlaybackService.GetSpotifyTrackId(
                    currentQueueItem.Track
                );
                var isTrackChangedExternally =
                    !string.IsNullOrWhiteSpace(playback.TrackId)
                    && !string.IsNullOrWhiteSpace(expectedTrackId)
                    && !string.Equals(
                        playback.TrackId,
                        expectedTrackId,
                        StringComparison.OrdinalIgnoreCase
                    );

                var isTrackAlmostEnded =
                    playback is { IsPlaying: false, DurationMs: > 0 }
                    && playback.ProgressMs >= playback.DurationMs - 1200;

                var graceMs = Math.Max(0, _spotifyConfiguration.UserPlaybackPriorityGraceMs);
                var isInsidePriorityGraceWindow =
                    graceMs > 0
                    && DateTime.Now - _lastSpotifyTrackPlayIssuedAtUtc
                        < TimeSpan.FromMilliseconds(graceMs);

                if (
                    _spotifyConfiguration.PrioritizeUserPlayback
                    && isTrackChangedExternally
                    && playback.IsPlaying
                    && !isInsidePriorityGraceWindow
                )
                {
                    logger.LogInformation(
                        "Обнаружено ручное воспроизведение в Spotify (TrackId={TrackId}) - SoundRequest поставлен на паузу",
                        playback.TrackId ?? "null"
                    );

                    await stateManager.SetPlaybackStateAsync(PlaybackState.Paused, notify: true);
                    _lastSpotifyCompletedQueueItemId = null;
                }
                else if (isTrackChangedExternally || isTrackAlmostEnded)
                {
                    await _spotifyMonitorTransitionLock.WaitAsync(ct);
                    try
                    {
                        if (_lastSpotifyCompletedQueueItemId != currentQueueItem.Id)
                        {
                            _lastSpotifyCompletedQueueItemId = currentQueueItem.Id;
                            await OnTrackEndedAsync(currentQueueItem.Track);
                        }
                    }
                    finally
                    {
                        _spotifyMonitorTransitionLock.Release();
                    }
                }
            }
        }
        else
        {
            _lastSpotifyCompletedQueueItemId = null;
        }
    }

    private async Task<bool> IsSpotifyModeAsync(CancellationToken ct)
    {
        var provider = _soundRequestConfiguration.Provider;
        var result = false;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var providerState = await db
            .SoundRequestRootState.AsNoTracking()
            .SingleOrDefaultAsync(
                s => s.Name == SoundRequestRootStateKeys.SoundRequestProvider,
                ct
            );

        if (
            providerState is { Value: not null }
            && TryParseProvider(providerState.Value, out var parsedProvider)
        )
        {
            provider = parsedProvider;
        }

        if (
            provider == SoundRequestProvider.Spotify
            && _spotifyConfiguration.Enabled
            && IsPlatformAllowed("Spotify")
        )
        {
            result = true;
        }

        return result;
    }

    private static bool TryParseProvider(string rawValue, out SoundRequestProvider provider)
    {
        var result = false;
        provider = SoundRequestProvider.YouTube;

        if (!string.IsNullOrWhiteSpace(rawValue))
        {
            var normalizedValue = rawValue.Trim();
            if (Enum.TryParse<SoundRequestProvider>(normalizedValue, true, out var byName))
            {
                provider = byName;
                result = true;
            }
            else if (int.TryParse(normalizedValue, out var numericValue))
            {
                if (Enum.IsDefined(typeof(SoundRequestProvider), numericValue))
                {
                    provider = (SoundRequestProvider)numericValue;
                    result = true;
                }
            }
        }

        return result;
    }

    private bool IsPlatformAllowed(string platformName)
    {
        var result = false;
        var enabledPlatforms = _soundRequestConfiguration.EnabledPlatforms;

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

    #endregion

    #region Database Operations

    private async Task UpdateQueueItemLastPlayedAsync(QueueItem queueItem)
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(_cancellationToken);

            var dbTrack = await db.Tracks.FirstOrDefaultAsync(
                t => t.Id == queueItem.TrackId,
                _cancellationToken
            );

            if (dbTrack != null)
            {
                dbTrack.LastTimePlays = DateTime.Now;
                db.Tracks.Update(dbTrack);
                await db.SaveChangesAsync(_cancellationToken);
            }
        }
        catch (Exception)
        {
            // Non-critical
        }
    }

    #endregion

    #region IDisposable

    public void Dispose()
    {
        if (!_disposed)
        {
            _spotifyMonitorTransitionLock.Dispose();
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }

    #endregion
}
