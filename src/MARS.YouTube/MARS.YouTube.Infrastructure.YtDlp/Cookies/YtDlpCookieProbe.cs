using MARS.YouTube.Application;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Infrastructure.YtDlp.Processes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Infrastructure.YtDlp.Cookies;

/// <summary>
/// Живая проверка кандидата cookies реальным yt-dlp: только метаданные, без
/// скачивания медиа, с тем же прокси, PO token и плагинами, что в production.
/// </summary>
public sealed class YtDlpCookieProbe : ICookieLiveProbe
{
    private const int MaxMessageDetailLength = 300;

    private readonly IYtDlpBinaryManager _binaryManager;
    private readonly IYtDlpProcessExecutor _processExecutor;
    private readonly YouTubeOptions _options;
    private readonly ILogger<YtDlpCookieProbe> _logger;
    private readonly SemaphoreSlim _concurrency;

    public YtDlpCookieProbe(
        IYtDlpBinaryManager binaryManager,
        IYtDlpProcessExecutor processExecutor,
        IOptions<YouTubeOptions> options,
        ILogger<YtDlpCookieProbe> logger
    )
    {
        _binaryManager = binaryManager;
        _processExecutor = processExecutor;
        _options = options.Value;
        _logger = logger;
        _concurrency = new SemaphoreSlim(_options.EffectiveCookieProbeMaxConcurrency);
    }

    public async Task<CookieProbeResult> ProbeAsync(
        CookieProvider provider,
        string netscapeCookies,
        CancellationToken cancellationToken
    )
    {
        var referenceUrl = provider switch
        {
            CookieProvider.YouTube => _options.CookieProbeYouTubeUrl,
            CookieProvider.YandexMusic => _options.CookieProbeYandexMusicUrl,
            _ => string.Empty,
        };

        if (string.IsNullOrWhiteSpace(referenceUrl))
        {
            return new CookieProbeResult(
                CookieProbeOutcome.Unavailable,
                "Не задан URL для живой проверки cookies; проверка не выполнена."
            );
        }

        var probeDirectory = Path.Combine(
            _options.PrivateCookiesDirectory,
            "probe-" + Guid.NewGuid().ToString("N")
        );
        var cookieFile = Path.Combine(probeDirectory, "candidate-cookies.txt");

        try
        {
            ManagedCookieRuntime.EnsurePrivateDirectory(_options);
            Directory.CreateDirectory(probeDirectory);
            ManagedCookieRuntime.SetDirectoryMode(
                probeDirectory,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            );

            await File.WriteAllTextAsync(
                cookieFile,
                netscapeCookies,
                new System.Text.UTF8Encoding(false),
                cancellationToken
            );
            // yt-dlp сохраняет cookies обратно в --cookies файл при завершении;
            // файл остаётся приватным: 0600 внутри каталога 0700 в tmpfs.
            ManagedCookieRuntime.SetFileMode(
                cookieFile,
                UnixFileMode.UserRead | UnixFileMode.UserWrite
            );

            await _concurrency.WaitAsync(cancellationToken);

            try
            {
                var executable = await _binaryManager.GetExecutablePathAsync(cancellationToken);
                var arguments = YtDlpArguments.BuildCookieProbe(
                    referenceUrl.Trim(),
                    _options,
                    cookieFile
                );
                var result = await _processExecutor.ExecuteAsync(
                    executable,
                    arguments,
                    _options.CookieProbeTimeout,
                    cancellationToken
                );

                return Classify(provider, result, cookieFile);
            }
            finally
            {
                _concurrency.Release();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (YtDlpException exception)
        {
            var message = exception.Kind switch
            {
                YtDlpFailureKind.Timeout => "Проверка cookies не завершилась за отведённое время.",
                YtDlpFailureKind.BinaryUnavailable =>
                    "yt-dlp недоступен; проверка cookies не выполнена.",
                _ => "Проверка cookies не выполнена: "
                    + Truncate(
                        YtDlpErrorSanitizer.Sanitize(exception.Detail, _options, cookieFile),
                        MaxMessageDetailLength
                    ),
            };

            return new CookieProbeResult(CookieProbeOutcome.Unavailable, message);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Живая проверка cookies провайдера {Provider} не выполнена из-за внутренней ошибки.",
                CookieProviderIds.ToSlug(provider)
            );

            return new CookieProbeResult(
                CookieProbeOutcome.Unavailable,
                "Проверка cookies не выполнена из-за внутренней ошибки."
            );
        }
        finally
        {
            TryDeleteDirectory(probeDirectory);
        }
    }

    private CookieProbeResult Classify(
        CookieProvider provider,
        YtDlpProcessResult result,
        string candidatePath
    )
    {
        if (result.TimedOut)
        {
            return new CookieProbeResult(
                CookieProbeOutcome.Unavailable,
                "Проверка cookies не завершилась за отведённое время."
            );
        }

        var standardError = result.StandardError ?? string.Empty;
        var isDefiniteFailure = CookieFailureDetector.IsCookieFailure(standardError);

        if (result.ExitCode != 0)
        {
            if (isDefiniteFailure)
            {
                return new CookieProbeResult(
                    CookieProbeOutcome.Rejected,
                    "Проверка cookies отклонена: yt-dlp сообщил об ошибке авторизации или недействительных cookies."
                );
            }

            var sanitized = YtDlpErrorSanitizer.Sanitize(standardError, _options, candidatePath);

            return new CookieProbeResult(
                CookieProbeOutcome.Unavailable,
                "Проверка cookies не выполнена: " + Truncate(sanitized, MaxMessageDetailLength)
            );
        }

        if (isDefiniteFailure)
        {
            return new CookieProbeResult(
                CookieProbeOutcome.Rejected,
                provider == CookieProvider.YandexMusic
                && standardError.Contains("smart_preview", StringComparison.OrdinalIgnoreCase)
                    ? "Проверка cookies отклонена: Яндекс.Музыка вернула только preview-поток."
                    : "Проверка cookies отклонена: yt-dlp сообщил об ошибке авторизации или недействительных cookies."
            );
        }

        try
        {
            var video = YtDlpJsonParser.ParseVideo(result.StandardOutput);

            if (
                provider == CookieProvider.YandexMusic
                && video.Formats.Any(format =>
                    format.FormatId.Contains("preview", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                return new CookieProbeResult(
                    CookieProbeOutcome.Rejected,
                    "Проверка cookies отклонена: Яндекс.Музыка вернула только preview-формат."
                );
            }
        }
        catch (YtDlpException)
        {
            return new CookieProbeResult(
                CookieProbeOutcome.Unavailable,
                "yt-dlp вернул неожиданный ответ; проверка cookies не выполнена."
            );
        }

        return new CookieProbeResult(
            CookieProbeOutcome.Verified,
            "Cookies проверены через yt-dlp."
        );
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : "…" + value[^maxLength..];

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
            // Временный каталог в tmpfs: best effort.
        }
        catch (UnauthorizedAccessException)
        {
            // Временный каталог в tmpfs: best effort.
        }
    }
}
