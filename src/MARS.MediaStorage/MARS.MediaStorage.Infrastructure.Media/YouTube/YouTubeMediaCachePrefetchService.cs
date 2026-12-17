using System.Threading.Channels;
using MARS.MediaStorage.Application.YouTubeCache;
using MARS.MediaStorage.Domain.Entities;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Concurrency;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wolverine;

namespace MARS.MediaStorage.Infrastructure.Media.YouTube;

/// <summary>
/// Фоновый прогрев YouTube-медиа в RAM-кеш.
/// </summary>
/// <remarks>
/// Очередь <see cref="Channel{T}"/> разбирают несколько воркеров
/// (<c>MaxConcurrentPrefetches</c>), но запросы одного ролика сериализуются
/// ключевым локом: аудио всегда скачивается первым, видео — следом. Скачивание
/// идёт во временный файл, затем читается в <see cref="ChunkedBuffer"/>; файл
/// удаляется в <c>finally</c> независимо от результата.
/// </remarks>
public sealed class YouTubeMediaCachePrefetchService
    : BackgroundService,
        IYouTubeMediaCachePrefetcher
{
    private const string FallbackFailureReason = "Не удалось скачать медиа YouTube.";

    private readonly Channel<YouTubeCachePrefetchRequest> _queue =
        Channel.CreateUnbounded<YouTubeCachePrefetchRequest>(
            new UnboundedChannelOptions { SingleReader = false, SingleWriter = false }
        );

    private readonly KeyedAsyncLock _videoLock = new();
    private readonly YouTubeCacheOptions _options;
    private readonly TimeProvider _timeProvider;

    private readonly IYouTubeApi _youTubeApi;
    private readonly IYouTubeMediaCacheRepository _repository;
    private readonly YouTubeMediaCacheStore _store;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IBusinessActivityLogger _businessActivity;
    private readonly ILogger<YouTubeMediaCachePrefetchService> _logger;

    public YouTubeMediaCachePrefetchService(
        IYouTubeApi youTubeApi,
        IYouTubeMediaCacheRepository repository,
        YouTubeMediaCacheStore store,
        IServiceScopeFactory scopeFactory,
        IOptions<YouTubeCacheOptions> options,
        TimeProvider timeProvider,
        IBusinessActivityLogger businessActivity,
        ILogger<YouTubeMediaCachePrefetchService> logger
    )
    {
        _youTubeApi = youTubeApi;
        _repository = repository;
        _store = store;
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _timeProvider = timeProvider;
        _businessActivity = businessActivity;
        _logger = logger;
    }

    public void Enqueue(YouTubeCachePrefetchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!_queue.Writer.TryWrite(request))
        {
            throw new InvalidOperationException("Очередь прогрева YouTube недоступна.");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var workerCount = Math.Max(1, _options.MaxConcurrentPrefetches);
        var workers = new Task[workerCount];

        for (var index = 0; index < workerCount; index++)
        {
            workers[index] = RunWorkerAsync(stoppingToken);
        }

        await Task.WhenAll(workers);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _queue.Writer.TryComplete();
        await base.StopAsync(cancellationToken);
    }

    /// <summary>
    /// Обрабатывает один запрос. Публичный, чтобы тест вызывал шаг воркера без
    /// запуска фонового цикла и ожидания по таймеру.
    /// </summary>
    public async Task ProcessAsync(
        YouTubeCachePrefetchRequest request,
        CancellationToken cancellationToken = default
    )
    {
        using var key = await _videoLock.AcquireAsync(request.VideoId, cancellationToken);
        var entry = await _repository.GetAsync(request.VideoId, cancellationToken);
        if (entry is null)
        {
            _logger.LogWarning(
                "YouTube cache prefetch for {VideoId} skipped: entry not found",
                request.VideoId
            );
            return;
        }

        if (!string.IsNullOrWhiteSpace(request.Url))
        {
            entry.Url = request.Url;
        }

        await LoadMetadataAsync(entry, cancellationToken);

        if (request.WantAudio)
        {
            await ProcessKindAsync(entry, YouTubeMediaKind.Audio, cancellationToken);
        }

        if (request.WantVideo)
        {
            await ProcessKindAsync(entry, YouTubeMediaKind.Video, cancellationToken);
        }
    }

    private async Task RunWorkerAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var request in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await ProcessAsync(request, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    _logger.LogError(
                        exception,
                        "YouTube cache prefetch for {VideoId} crashed",
                        request.VideoId
                    );
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Штатная остановка хоста.
        }
    }

    private async Task ProcessKindAsync(
        YouTubeMediaCacheEntry entry,
        YouTubeMediaKind kind,
        CancellationToken cancellationToken
    )
    {
        if (GetStatus(entry, kind) == YouTubeMediaCacheStatus.Ready)
        {
            return;
        }

        var failureReason = FallbackFailureReason;
        Exception? lastException = null;

        for (var attempt = 0; attempt <= _options.RetryCount; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            entry.AttemptCount++;
            SetStatus(entry, kind, YouTubeMediaCacheStatus.Downloading);
            entry.UpdatedAtUtc = _timeProvider.GetUtcNow();
            await _repository.UpdateAsync(entry, cancellationToken);

            try
            {
                var downloaded = await DownloadAsync(entry, kind, cancellationToken);
                _store.Write(
                    entry.VideoId,
                    kind,
                    downloaded.Buffer,
                    downloaded.FormatId,
                    downloaded.Container
                );

                SetStatus(entry, kind, YouTubeMediaCacheStatus.Ready);
                SetBytes(entry, kind, downloaded.Buffer.Length);
                SetFormatId(entry, kind, downloaded.FormatId);
                SetContainer(entry, kind, downloaded.Container);

                // Общая причина отказа не должна затираться успехом второго
                // вида: иначе Failed-аудио теряет объяснение.
                if (
                    GetStatus(
                        entry,
                        kind == YouTubeMediaKind.Audio
                            ? YouTubeMediaKind.Video
                            : YouTubeMediaKind.Audio
                    ) != YouTubeMediaCacheStatus.Failed
                )
                {
                    entry.FailureReason = null;
                }

                entry.UpdatedAtUtc = _timeProvider.GetUtcNow();
                await _repository.UpdateAsync(entry, cancellationToken);

                await PublishAsync(entry, kind, succeeded: true, failureReason: null);

                _businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "youtube-cache",
                        Action = "prefetched",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "service",
                        ActorDisplayName = "MARS.MediaStorage",
                        Platform = "YouTube",
                        SubjectType = "youtube-video",
                        SubjectId = entry.VideoId,
                        Summary =
                            $"медиа YouTube ({YouTubeCachePaths.KindName(kind)}) загружено в кэш",
                        Metadata = new Dictionary<string, string?>
                        {
                            ["kind"] = YouTubeCachePaths.KindName(kind),
                            ["bytes"] = downloaded.Buffer.Length.ToString(
                                System.Globalization.CultureInfo.InvariantCulture
                            ),
                        },
                    }
                );

                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                lastException = exception;
                failureReason = Sanitize(exception.Message);
                _logger.LogWarning(
                    exception,
                    "YouTube cache download {Kind} for {VideoId} failed (attempt {Attempt} of {Total})",
                    YouTubeCachePaths.KindName(kind),
                    entry.VideoId,
                    attempt + 1,
                    _options.RetryCount + 1
                );

                if (attempt < _options.RetryCount)
                {
                    await Task.Delay(BackoffDelay(attempt), cancellationToken);
                }
            }
        }

        SetStatus(entry, kind, YouTubeMediaCacheStatus.Failed);
        entry.FailureReason = failureReason;
        entry.UpdatedAtUtc = _timeProvider.GetUtcNow();
        await _repository.UpdateAsync(entry, cancellationToken);

        await PublishAsync(entry, kind, succeeded: false, failureReason);

        var failedActivity = new BusinessActivity
        {
            Category = "youtube-cache",
            Action = "prefetch-failed",
            Outcome = BusinessActivityOutcome.Failed,
            Level = BusinessActivityLevel.Error,
            ActorType = "service",
            ActorDisplayName = "MARS.MediaStorage",
            Platform = "YouTube",
            SubjectType = "youtube-video",
            SubjectId = entry.VideoId,
            Summary =
                $"не удалось загрузить медиа YouTube ({YouTubeCachePaths.KindName(kind)}) в кэш",
            Metadata = new Dictionary<string, string?>
            {
                ["kind"] = YouTubeCachePaths.KindName(kind),
                ["attempts"] = entry.AttemptCount.ToString(
                    System.Globalization.CultureInfo.InvariantCulture
                ),
            },
        };

        if (lastException is null)
        {
            _businessActivity.Log(failedActivity);
        }
        else
        {
            _businessActivity.Log(failedActivity, lastException);
        }
    }

    private async Task<DownloadedMedia> DownloadAsync(
        YouTubeMediaCacheEntry entry,
        YouTubeMediaKind kind,
        CancellationToken cancellationToken
    )
    {
        var workDirectory = ResolveWorkDirectory();
        Directory.CreateDirectory(workDirectory);

        var extension = ".download";
        var tempPath = Path.Combine(
            workDirectory,
            $"ytcache-{entry.VideoId}-{YouTubeCachePaths.KindName(kind)}-{Guid.NewGuid():N}{extension}"
        );

        try
        {
            string formatId;
            string? container;

            if (kind == YouTubeMediaKind.Video)
            {
                var stream = await SelectVideoStreamAsync(entry.VideoId, cancellationToken);
                formatId = stream.FormatId;

                // Контейнер берётся из фактического файла ответа, а не
                // зашивается в mp4: расширение URL и MIME обязаны совпадать
                // с байтами. Если сервис не сообщил контейнер, остаётся
                // контейнер выбранного потока.
                var downloadedContainer = await _youTubeApi.DownloadVideoAsync(
                    entry.VideoId,
                    stream,
                    tempPath,
                    cancellationToken
                );

                container =
                    YouTubeCachePaths.NormalizeContainer(downloadedContainer)
                    ?? YouTubeCachePaths.NormalizeContainer(stream.Container);
            }
            else
            {
                var stream = await SelectAudioStreamAsync(entry.VideoId, cancellationToken);
                formatId = stream.FormatId;
                container = YouTubeCachePaths.NormalizeContainer(stream.Container);

                await _youTubeApi.DownloadAsync(entry.VideoId, stream, tempPath, cancellationToken);
            }

            var buffer = await ReadFileAsync(tempPath, cancellationToken);

            return new DownloadedMedia(buffer, formatId, container);
        }
        finally
        {
            TryDelete(tempPath);
        }
    }

    private async Task<YouTubeAudioStream> SelectAudioStreamAsync(
        string videoId,
        CancellationToken cancellationToken
    )
    {
        var streams = await _youTubeApi.GetAudioStreamsAsync(videoId, cancellationToken);

        // m4a — единственный контейнер, который браузер уверенно играет как
        // audio/mp4. Сначала ищем лучший m4a, и только если его нет, берём
        // лучший поток в его реальном контейнере.
        var best =
            streams
                .Where(stream => YouTubeCachePaths.NormalizeContainer(stream.Container) == "m4a")
                .OrderByDescending(stream => stream.BitsPerSecond)
                .ThenByDescending(stream => stream.IsAudioOnly)
                .FirstOrDefault()
            ?? streams
                .OrderByDescending(stream => stream.BitsPerSecond)
                .ThenByDescending(stream => stream.IsAudioOnly)
                .FirstOrDefault();

        return best
            ?? throw new InvalidOperationException("YouTube не вернул аудиопотоки для ролика.");
    }

    private async Task<YouTubeVideoStream> SelectVideoStreamAsync(
        string videoId,
        CancellationToken cancellationToken
    )
    {
        var streams = await _youTubeApi.GetVideoStreamsAsync(videoId, cancellationToken);
        var maxHeight = _options.VideoMaxHeight;

        var candidates =
            maxHeight > 0
                ? streams.Where(stream => stream.Height > 0 && stream.Height <= maxHeight)
                : streams.Where(stream => stream.Height > 0);

        // Сначала максимальная высота в пределах лимита, при равной высоте —
        // muxed: он несёт звук сам. Video-only допустим: DownloadVideoAsync
        // докачает bestaudio через withAudio, поэтому качество не теряем ради
        // muxed-потока ниже лимита.
        var best = candidates
            .OrderByDescending(stream => stream.Height)
            .ThenByDescending(stream => stream.HasAudio)
            .ThenByDescending(stream => stream.BitsPerSecond)
            .FirstOrDefault();

        if (best is null && maxHeight > 0)
        {
            // Ролик может не иметь потоков ниже лимита: лучше взять лучший
            // доступный, чем отказать в прогреве целиком.
            best = streams
                .OrderByDescending(stream => stream.Height)
                .ThenByDescending(stream => stream.HasAudio)
                .ThenByDescending(stream => stream.BitsPerSecond)
                .FirstOrDefault();
        }

        return best
            ?? throw new InvalidOperationException("YouTube не вернул видеопотоки для ролика.");
    }

    private async Task<ChunkedBuffer> ReadFileAsync(
        string path,
        CancellationToken cancellationToken
    )
    {
        var chunkSize = Math.Max(1, _options.ChunkSizeBytes);
        var buffer = new ChunkedBuffer(chunkSize);
        var readBuffer = new byte[chunkSize];

        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            useAsync: true
        );

        while (true)
        {
            var read = await stream.ReadAsync(readBuffer, cancellationToken);
            if (read == 0)
            {
                break;
            }

            buffer.Append(readBuffer.AsSpan(0, read));
        }

        buffer.Complete();

        return buffer;
    }

    private async Task LoadMetadataAsync(
        YouTubeMediaCacheEntry entry,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var video = await _youTubeApi.GetVideoAsync(entry.Url, cancellationToken);
            if (video is null)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(video.Title))
            {
                entry.Title = video.Title;
            }

            entry.Author = video.Author ?? entry.Author;
            entry.ArtworkUrl = video.ThumbnailUrl ?? entry.ArtworkUrl;

            if (video.Duration is { } duration && duration > TimeSpan.Zero)
            {
                entry.DurationSeconds = duration.TotalSeconds;
            }

            entry.UpdatedAtUtc = _timeProvider.GetUtcNow();
            await _repository.UpdateAsync(entry, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "YouTube cache metadata for {VideoId} unavailable; continuing with download",
                entry.VideoId
            );
        }
    }

    private async Task PublishAsync(
        YouTubeMediaCacheEntry entry,
        YouTubeMediaKind kind,
        bool succeeded,
        string? failureReason
    )
    {
        try
        {
            // IMessageBus в Wolverine 6 scoped: singleton-служба не имеет права
            // брать его из корневого провайдера — ValidateScopes в Development
            // бросил бы, а публикация потерялась. Свой scope на каждое событие
            // разрывает captive-зависимость.
            await using var scope = _scopeFactory.CreateAsyncScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            var status = succeeded ? "ready" : "failed";

            await bus.PublishAsync(
                new YouTubeMediaCacheCompletedEvent
                {
                    VideoId = entry.VideoId,
                    Kind = YouTubeCachePaths.KindName(kind),
                    Succeeded = succeeded,
                    Status = status,
                    MediaUrl = succeeded
                        ? YouTubeCachePaths.MediaUrl(
                            _options.PublicPathPrefix,
                            entry.VideoId,
                            kind,
                            GetContainer(entry, kind)
                        )
                        : null,
                    FailureReason = failureReason,
                    CompletedAtUtc = _timeProvider.GetUtcNow(),
                }
            );
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Failed to publish YouTube cache completion event for {VideoId} {Kind}",
                entry.VideoId,
                YouTubeCachePaths.KindName(kind)
            );
        }
    }

    private string ResolveWorkDirectory() =>
        string.IsNullOrWhiteSpace(_options.WorkDirectory)
            ? Path.GetTempPath()
            : _options.WorkDirectory;

    private static TimeSpan BackoffDelay(int attempt) =>
        attempt == 0 ? TimeSpan.FromSeconds(2) : TimeSpan.FromSeconds(5);

    private static string Sanitize(string? message)
    {
        var text = string.IsNullOrWhiteSpace(message) ? FallbackFailureReason : message.Trim();

        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var index = 0; index < words.Length; index++)
        {
            if (
                words[index].StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || words[index].StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            )
            {
                words[index] = "<url>";
            }
        }

        var sanitized = string.Join(' ', words);
        if (sanitized.Length == 0)
        {
            sanitized = FallbackFailureReason;
        }

        return sanitized.Length <= 1000 ? sanitized : sanitized[..1000];
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static YouTubeMediaCacheStatus GetStatus(
        YouTubeMediaCacheEntry entry,
        YouTubeMediaKind kind
    ) => kind == YouTubeMediaKind.Video ? entry.VideoStatus : entry.AudioStatus;

    private static void SetStatus(
        YouTubeMediaCacheEntry entry,
        YouTubeMediaKind kind,
        YouTubeMediaCacheStatus status
    )
    {
        if (kind == YouTubeMediaKind.Video)
        {
            entry.VideoStatus = status;
        }
        else
        {
            entry.AudioStatus = status;
        }
    }

    private static void SetBytes(YouTubeMediaCacheEntry entry, YouTubeMediaKind kind, long bytes)
    {
        if (kind == YouTubeMediaKind.Video)
        {
            entry.VideoBytes = bytes;
        }
        else
        {
            entry.AudioBytes = bytes;
        }
    }

    private static void SetFormatId(
        YouTubeMediaCacheEntry entry,
        YouTubeMediaKind kind,
        string? formatId
    )
    {
        if (kind == YouTubeMediaKind.Video)
        {
            entry.VideoFormatId = formatId;
        }
        else
        {
            entry.AudioFormatId = formatId;
        }
    }

    private static void SetContainer(
        YouTubeMediaCacheEntry entry,
        YouTubeMediaKind kind,
        string? container
    )
    {
        if (kind == YouTubeMediaKind.Video)
        {
            entry.VideoContainer = container;
        }
        else
        {
            entry.AudioContainer = container;
        }
    }

    private static string? GetContainer(YouTubeMediaCacheEntry entry, YouTubeMediaKind kind) =>
        kind == YouTubeMediaKind.Video ? entry.VideoContainer : entry.AudioContainer;

    private sealed record DownloadedMedia(
        ChunkedBuffer Buffer,
        string? FormatId,
        string? Container
    );
}
