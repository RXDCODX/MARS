using MARS.YouTube.Application;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Infrastructure.YtDlp.Processes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Infrastructure.YtDlp.Cookies;

/// <summary>
/// Живая проверка кандидата cookies реальным yt-dlp: эталонный трек и
/// запомненные canary-цели, только метаданные, без скачивания медиа.
/// </summary>
public sealed class YtDlpCookieProbe : ICookieLiveProbe
{
    private const int MaxMessageDetailLength = 300;
    private const int TruncatedTailLength = 100;
    private const int MaxCanaryTargets = 3;

    private static readonly string[] YouTubeAuthCookieNames = ["__Secure-3PSID", "LOGIN_INFO"];

    private readonly IYtDlpBinaryManager _binaryManager;
    private readonly IYtDlpProcessExecutor _processExecutor;
    private readonly YouTubeOptions _options;
    private readonly ILogger<YtDlpCookieProbe> _logger;
    private readonly ICookieProbeTargetStore? _probeTargetStore;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _concurrency;

    public YtDlpCookieProbe(
        IYtDlpBinaryManager binaryManager,
        IYtDlpProcessExecutor processExecutor,
        IOptions<YouTubeOptions> options,
        ILogger<YtDlpCookieProbe> logger,
        ICookieProbeTargetStore? probeTargetStore = null,
        TimeProvider? timeProvider = null
    )
    {
        _binaryManager = binaryManager;
        _processExecutor = processExecutor;
        _options = options.Value;
        _logger = logger;
        _probeTargetStore = probeTargetStore;
        _timeProvider = timeProvider ?? TimeProvider.System;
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
                "Не задан URL для живой проверки cookies; проверка не выполнена.",
                CookieProbeStage.Reference
            );
        }

        var trimmedReferenceUrl = referenceUrl.Trim();

        if (provider == CookieProvider.YouTube && !HasYouTubeAuthCookie(netscapeCookies))
        {
            return new CookieProbeResult(
                CookieProbeOutcome.Rejected,
                "Проверка cookies отклонена: в файле нет cookies авторизации YouTube (__Secure-3PSID или LOGIN_INFO). Войдите в YouTube в браузере с установленным userscript MARS и дождитесь синхронизации cookies.",
                CookieProbeStage.Precheck
            );
        }

        var probeDirectory = Path.Combine(
            _options.PrivateCookiesDirectory,
            "probe-" + Guid.NewGuid().ToString("N")
        );
        var cookieFile = Path.Combine(probeDirectory, "candidate-cookies.txt");
        var currentStage = CookieProbeStage.Reference;
        var currentTarget = trimmedReferenceUrl;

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
                var referenceResult = await RunProbeAsync(
                    executable,
                    trimmedReferenceUrl,
                    cookieFile,
                    cancellationToken
                );
                var reference = Classify(
                    provider,
                    referenceResult,
                    cookieFile,
                    CookieProbeStage.Reference,
                    trimmedReferenceUrl
                );

                if (reference.Outcome != CookieProbeOutcome.Verified)
                {
                    return reference;
                }

                return await VerifyCanariesAsync(
                    provider,
                    executable,
                    cookieFile,
                    reference,
                    cancellationToken,
                    (stage, target) =>
                    {
                        currentStage = stage;
                        currentTarget = target;
                    }
                );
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

            return new CookieProbeResult(
                CookieProbeOutcome.Unavailable,
                message,
                currentStage,
                currentTarget
            );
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
                "Проверка cookies не выполнена из-за внутренней ошибки.",
                currentStage,
                currentTarget
            );
        }
        finally
        {
            TryDeleteDirectory(probeDirectory);
        }
    }

    private async Task<CookieProbeResult> VerifyCanariesAsync(
        CookieProvider provider,
        string executable,
        string cookieFile,
        CookieProbeResult reference,
        CancellationToken cancellationToken,
        Action<CookieProbeStage, string>? onStage = null
    )
    {
        if (_probeTargetStore is null)
        {
            return reference;
        }

        IReadOnlyList<CookieProbeTarget> targets;

        try
        {
            targets = await _probeTargetStore.GetForProbeAsync(
                provider,
                MaxCanaryTargets,
                cancellationToken
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Не удалось загрузить canary-цели проверки cookies провайдера {Provider}.",
                CookieProviderIds.ToSlug(provider)
            );

            return new CookieProbeResult(
                CookieProbeOutcome.Unavailable,
                "Проверка cookies не выполнена: не удалось загрузить canary-цели."
            );
        }

        foreach (var target in targets.Take(MaxCanaryTargets))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var targetUrl = target.Target.Trim();
            onStage?.Invoke(CookieProbeStage.Canary, targetUrl);
            var result = await RunProbeAsync(executable, targetUrl, cookieFile, cancellationToken);
            var outcome = Classify(
                provider,
                result,
                cookieFile,
                CookieProbeStage.Canary,
                targetUrl
            );

            if (outcome.Outcome == CookieProbeOutcome.Verified)
            {
                await _probeTargetStore.RecordCheckResultAsync(
                    provider,
                    target.Target,
                    _timeProvider.GetUtcNow(),
                    CookieProbeOutcome.Verified,
                    null,
                    cancellationToken
                );
                continue;
            }

            if (outcome.Outcome == CookieProbeOutcome.Rejected)
            {
                await _probeTargetStore.RecordCheckResultAsync(
                    provider,
                    target.Target,
                    _timeProvider.GetUtcNow(),
                    CookieProbeOutcome.Rejected,
                    outcome.Message,
                    cancellationToken
                );

                return outcome;
            }

            if (
                !result.TimedOut
                && result.ExitCode != 0
                && YtDlpFailureClassifier.IsUnavailable(result.StandardError)
            )
            {
                await _probeTargetStore.RemoveAsync(provider, target.Target, cancellationToken);
                continue;
            }

            await _probeTargetStore.RecordCheckResultAsync(
                provider,
                target.Target,
                _timeProvider.GetUtcNow(),
                CookieProbeOutcome.Unavailable,
                outcome.Message,
                cancellationToken
            );

            return outcome;
        }

        return reference;
    }

    private Task<YtDlpProcessResult> RunProbeAsync(
        string executable,
        string url,
        string cookieFile,
        CancellationToken cancellationToken
    ) =>
        _processExecutor.ExecuteAsync(
            executable,
            YtDlpArguments.BuildCookieProbe(url, _options, cookieFile),
            _options.CookieProbeTimeout,
            cancellationToken
        );

    private CookieProbeResult Classify(
        CookieProvider provider,
        YtDlpProcessResult result,
        string candidatePath,
        CookieProbeStage stage,
        string failedTarget
    )
    {
        var outcome = ClassifyOutcome(provider, result, candidatePath);

        if (outcome.Outcome == CookieProbeOutcome.Verified)
        {
            return outcome;
        }

        return outcome with
        {
            Stage = stage,
            FailedTarget = failedTarget,
        };
    }

    private CookieProbeResult ClassifyOutcome(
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

    private static bool HasYouTubeAuthCookie(string netscapeCookies)
    {
        var parsed = NetscapeCookieJar.ParseAndFilter(netscapeCookies, CookieProvider.YouTube);

        return parsed.Success
            && parsed.Cookies.Any(cookie =>
                YouTubeAuthCookieNames.Any(name =>
                    string.Equals(cookie.Name, name, StringComparison.Ordinal)
                )
            );
    }

    private static string Truncate(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        var tailLength = Math.Min(TruncatedTailLength, Math.Max(0, maxLength - 1));
        var headLength = Math.Max(0, maxLength - tailLength - 1);

        return value[..headLength] + "…" + value[^tailLength..];
    }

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
