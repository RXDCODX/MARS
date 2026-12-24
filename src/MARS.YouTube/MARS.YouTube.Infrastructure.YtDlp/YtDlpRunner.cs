using MARS.Shared.Constants.YouTube;
using MARS.YouTube.Application;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Models;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Infrastructure.YtDlp.Processes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Infrastructure.YtDlp;

/// <summary>
/// Запускает yt-dlp, ограничивает параллелизм и превращает ответы процесса в
/// прикладные модели.
/// </summary>
public sealed class YtDlpRunner : IYtDlpRunner
{
    private const string PreviewUnavailableMessage =
        "Доступен только preview-фрагмент трека; полный трек недоступен без подписки.";

    private readonly IYtDlpBinaryManager _binaryManager;
    private readonly IYtDlpProcessExecutor _processExecutor;
    private readonly YouTubeOptions _options;
    private readonly ILogger<YtDlpRunner> _logger;
    private readonly ICookieSourceResolver? _cookieSourceResolver;
    private readonly ICookieNotifier? _cookieNotifier;
    private readonly ICookieProbeTargetRecorder? _cookieProbeTargetRecorder;
    private readonly SemaphoreSlim _concurrency;
    private readonly SemaphoreSlim _metadataConcurrency;

    public YtDlpRunner(
        IYtDlpBinaryManager binaryManager,
        IYtDlpProcessExecutor processExecutor,
        IOptions<YouTubeOptions> options,
        ILogger<YtDlpRunner> logger,
        ICookieSourceResolver? cookieSourceResolver = null,
        ICookieNotifier? cookieNotifier = null,
        ICookieProbeTargetRecorder? probeTargetRecorder = null
    )
    {
        _binaryManager = binaryManager;
        _processExecutor = processExecutor;
        _options = options.Value;
        _logger = logger;
        _cookieSourceResolver = cookieSourceResolver;
        _cookieNotifier = cookieNotifier;
        _cookieProbeTargetRecorder = probeTargetRecorder;
        _concurrency = new SemaphoreSlim(_options.EffectiveMaxConcurrentDownloads);
        _metadataConcurrency = new SemaphoreSlim(_options.EffectiveMetadataMaxConcurrency);
    }

    public Task<YtDlpVideoInfo> FetchVideoAsync(
        string videoId,
        CancellationToken cancellationToken
    ) =>
        NotifyOnCookieFailureAsync(
            CookieProvider.YouTube,
            YouTubeUrls.Watch(videoId),
            () => FetchVideoCoreAsync(videoId, cancellationToken),
            cancellationToken
        );

    private async Task<YtDlpVideoInfo> FetchVideoCoreAsync(
        string videoId,
        CancellationToken cancellationToken
    )
    {
        var json = await RunJsonAsync(
            YtDlpArguments.BuildMetadata(YouTubeUrls.Watch(videoId), _options, ResolveCookies()),
            cancellationToken
        );

        return YtDlpJsonParser.ParseVideo(json);
    }

    public async Task<IReadOnlyList<YtDlpSearchItem>> SearchAsync(
        string query,
        int limit,
        CancellationToken cancellationToken
    )
    {
        var json = await RunJsonAsync(
            YtDlpArguments.BuildSearch(query, limit, _options, ResolveCookies()),
            cancellationToken
        );

        return YtDlpJsonParser.ParseEntries(json, limit);
    }

    public async Task<IReadOnlyList<YtDlpPlaylistItem>> SearchPlaylistsAsync(
        string query,
        int limit,
        CancellationToken cancellationToken
    )
    {
        var json = await RunJsonAsync(
            YtDlpArguments.BuildPlaylistSearch(
                YouTubeUrls.PlaylistSearch(query),
                limit,
                _options,
                ResolveCookies()
            ),
            cancellationToken
        );

        return YtDlpJsonParser.ParsePlaylists(json, limit);
    }

    public async Task<IReadOnlyList<YtDlpSearchItem>> GetPlaylistVideosAsync(
        string playlistUrl,
        int limit,
        CancellationToken cancellationToken
    )
    {
        var json = await RunJsonAsync(
            YtDlpArguments.BuildPlaylistVideos(playlistUrl, _options, ResolveCookies()),
            cancellationToken
        );

        return YtDlpJsonParser.ParseEntries(json, limit);
    }

    public Task<YtDlpVideoInfo> FetchMediaAsync(string url, CancellationToken cancellationToken) =>
        NotifyOnCookieFailureAsync(
            ResolveCookieProvider(url),
            url,
            () => FetchMediaCoreAsync(url, cancellationToken),
            cancellationToken
        );

    private async Task<YtDlpVideoInfo> FetchMediaCoreAsync(
        string url,
        CancellationToken cancellationToken
    )
    {
        var json = await RunJsonAsync(
            YtDlpArguments.BuildMetadata(url, _options, ResolveCookies()),
            cancellationToken
        );

        return YtDlpJsonParser.ParseVideo(json);
    }

    public async Task<IReadOnlyList<YtDlpSearchItem>> FetchMediaPlaylistAsync(
        string url,
        int limit,
        CancellationToken cancellationToken
    )
    {
        var effectiveLimit = YouTubeUrls.IsYandexMusicUrl(url)
            ? Math.Clamp(limit, 1, YtDlpArgumentsConstants.YandexMusicPlaylistMaxLimit)
            : limit;
        var json = await RunJsonAsync(
            YtDlpArguments.BuildMediaPlaylistVideos(url, limit, _options, ResolveCookies()),
            cancellationToken
        );

        return YtDlpJsonParser.ParseEntries(json, effectiveLimit);
    }

    public Task<YtDlpDownloadResult> DownloadAsync(
        YtDlpDownloadRequest request,
        CancellationToken cancellationToken
    )
    {
        var target = request.SourceUrl ?? YouTubeUrls.Watch(request.VideoId);

        return NotifyOnCookieFailureAsync(
            ResolveCookieProvider(target),
            target,
            () => DownloadCoreAsync(request, cancellationToken),
            cancellationToken
        );
    }

    private async Task<YtDlpDownloadResult> DownloadCoreAsync(
        YtDlpDownloadRequest request,
        CancellationToken cancellationToken
    )
    {
        var cookies = ResolveCookies();

        for (var attempt = 0; ; attempt++)
        {
            var directory = Path.Combine(_options.WorkDirectory, $"download-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);

            var outputTemplate = Path.Combine(directory, "%(id)s.%(ext)s");
            var titleFilePath = Path.Combine(directory, ".youtube-title.txt");
            var formatIdFilePath = Path.Combine(directory, ".youtube-format.txt");

            try
            {
                var arguments = YtDlpArguments.BuildDownload(
                    request,
                    _options,
                    outputTemplate,
                    titleFilePath,
                    formatIdFilePath,
                    cookies
                );

                var execution = await ExecuteAsync(
                    arguments,
                    _options.DownloadTimeout,
                    _concurrency,
                    cancellationToken
                );

                if (
                    execution.StandardError.Contains(
                        "smart_preview",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    throw YtDlpException.NotFound(PreviewUnavailableMessage);
                }

                var filePath = FindDownloadedFile(directory, titleFilePath, formatIdFilePath);
                var formatId =
                    ReadPrintedValue(formatIdFilePath)
                    ?? request.FormatId
                    ?? YtDlpArguments.BuildSelector(request);

                if (formatId.Contains("preview", StringComparison.OrdinalIgnoreCase))
                {
                    throw YtDlpException.NotFound(PreviewUnavailableMessage);
                }

                return new YtDlpDownloadResult(
                    filePath,
                    directory,
                    ReadPrintedValue(titleFilePath) ?? request.VideoId,
                    formatId
                );
            }
            catch (YtDlpException exception) when (attempt == 0 && IsForbidden(exception.Detail))
            {
                _logger.LogWarning(
                    "yt-dlp download for {VideoId} received 403; retrying once with a fresh extraction.",
                    request.VideoId
                );
                TryDeleteDirectory(directory);
            }
            catch
            {
                TryDeleteDirectory(directory);
                throw;
            }
        }
    }

    private async Task<T> NotifyOnCookieFailureAsync<T>(
        CookieProvider? provider,
        string? target,
        Func<Task<T>> action,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await action();
        }
        catch (YtDlpException exception)
            when (provider is not null && CookieFailureDetector.IsCookieFailure(exception.Detail))
        {
            if (_cookieNotifier is not null)
            {
                try
                {
                    await _cookieNotifier.NotifyTrackFailureAsync(
                        provider.Value,
                        exception.Detail,
                        cancellationToken
                    );
                }
                catch (Exception notifyException)
                {
                    _logger.LogWarning(
                        notifyException,
                        "Не удалось обработать уведомление о cookies для {Provider}.",
                        CookieProviderIds.ToSlug(provider.Value)
                    );
                }
            }

            if (_cookieProbeTargetRecorder is not null)
            {
                try
                {
                    await _cookieProbeTargetRecorder.RecordFailureAsync(
                        provider.Value,
                        target,
                        cancellationToken
                    );
                }
                catch (Exception recordException)
                {
                    _logger.LogWarning(
                        recordException,
                        "Не удалось запомнить canary-цель cookies для {Provider}.",
                        CookieProviderIds.ToSlug(provider.Value)
                    );
                }
            }

            throw;
        }
    }

    private static CookieProvider? ResolveCookieProvider(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        if (YouTubeUrls.IsYandexMusicUrl(url))
        {
            return CookieProvider.YandexMusic;
        }

        return YouTubeUrls.IsYouTubeUrl(url) ? CookieProvider.YouTube : null;
    }

    private CookieFileSelection? ResolveCookies() =>
        _cookieSourceResolver is null
            ? null
            : new CookieFileSelection(_cookieSourceResolver.Resolve().CookiesFile);

    private static bool IsForbidden(string detail) =>
        detail.Contains("HTTP Error 403", StringComparison.OrdinalIgnoreCase)
        || detail.Contains("403: Forbidden", StringComparison.OrdinalIgnoreCase);

    private async Task<string> RunJsonAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken
    )
    {
        var result = await ExecuteAsync(
            arguments,
            _options.MetadataTimeout,
            _metadataConcurrency,
            cancellationToken
        );

        return result.StandardOutput;
    }

    private async Task<YtDlpProcessResult> ExecuteAsync(
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        SemaphoreSlim concurrency,
        CancellationToken cancellationToken
    )
    {
        var executable = await _binaryManager.GetExecutablePathAsync(cancellationToken);

        await concurrency.WaitAsync(cancellationToken);

        YtDlpProcessResult result;

        try
        {
            result = await _processExecutor.ExecuteAsync(
                executable,
                arguments,
                timeout,
                cancellationToken
            );
        }
        finally
        {
            concurrency.Release();
        }

        if (result.TimedOut)
        {
            _logger.LogWarning("yt-dlp did not finish within {Timeout}.", timeout);

            throw YtDlpException.Timeout(
                $"yt-dlp did not finish within {timeout.TotalSeconds:0} seconds."
            );
        }

        if (result.ExitCode != 0)
        {
            throw ToFailure(result.StandardError);
        }

        return result;
    }

    private YtDlpException ToFailure(string standardError)
    {
        if (YtDlpFailureClassifier.IsUnavailable(standardError))
        {
            return YtDlpException.NotFound("The YouTube video is not available.");
        }

        return YtDlpException.ProcessFailed(YtDlpErrorSanitizer.Sanitize(standardError, _options));
    }

    private static string FindDownloadedFile(
        string directory,
        string titleFilePath,
        string formatIdFilePath
    )
    {
        var file = Directory
            .EnumerateFiles(directory)
            .Where(path =>
                !string.Equals(path, titleFilePath, StringComparison.Ordinal)
                && !string.Equals(path, formatIdFilePath, StringComparison.Ordinal)
                && !path.EndsWith(".part", StringComparison.OrdinalIgnoreCase)
                && !path.EndsWith(".ytdl", StringComparison.OrdinalIgnoreCase)
                && !path.EndsWith(".temp", StringComparison.OrdinalIgnoreCase)
            )
            .Where(path => new FileInfo(path).Length > 0)
            .OrderByDescending(path => new FileInfo(path).Length)
            .FirstOrDefault();

        if (file is null)
        {
            throw YtDlpException.InvalidResponse("yt-dlp finished without producing a media file.");
        }

        return file;
    }

    private static string? ReadPrintedValue(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            var value = File.ReadAllText(path).Trim();

            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static void TryDeleteDirectory(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Каталог уже удалён или занят: временный мусор уберёт следующая попытка.
        }
        catch (UnauthorizedAccessException)
        {
            // То же: не превращаем ошибку уборки в ошибку запроса.
        }
    }
}
