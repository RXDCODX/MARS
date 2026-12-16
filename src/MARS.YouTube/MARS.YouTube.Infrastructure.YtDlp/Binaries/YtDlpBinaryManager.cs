using System.Runtime.InteropServices;
using MARS.YouTube.Application;
using MARS.YouTube.Application.Models;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Infrastructure.YtDlp.Binaries;

/// <summary>
/// Держит версии yt-dlp в <c>versions/</c>, ведёт симлинк <c>current</c> и
/// бутстрапит бинарь при первом обращении.
/// </summary>
/// <remarks>
/// Подмена <c>current</c> атомарна: новый файл сначала появляется в
/// <c>versions/</c>, затем указатель переименовывается поверх старого. Процессы,
/// уже запущенные со старого файла, доживают на нём, новые берут новую версию.
/// На Windows симлинк может требовать прав, поэтому используется копия —
/// семантика указателя сохраняется, атомарность обеспечивает <c>File.Move</c>.
/// </remarks>
public sealed class YtDlpBinaryManager : IYtDlpBinaryManager
{
    private const int VersionsToKeep = 3;

    private readonly YouTubeOptions _options;
    private readonly IYtDlpBinaryDownloader _downloader;
    private readonly IYtDlpBinaryValidator _validator;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<YtDlpBinaryManager> _logger;
    private readonly SemaphoreSlim _bootstrapLock = new(1, 1);
    private readonly SemaphoreSlim _updateLock = new(1, 1);
    private readonly object _stateLock = new();

    private string? _version;
    private DateTimeOffset? _lastUpdateCheckUtc;
    private DateTimeOffset? _lastUpdatedUtc;

    public YtDlpBinaryManager(
        IOptions<YouTubeOptions> options,
        IYtDlpBinaryDownloader downloader,
        IYtDlpBinaryValidator validator,
        TimeProvider timeProvider,
        ILogger<YtDlpBinaryManager> logger
    )
    {
        _options = options.Value;
        _downloader = downloader;
        _validator = validator;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public YtDlpBinaryStatus GetStatus()
    {
        lock (_stateLock)
        {
            return new YtDlpBinaryStatus(
                _version,
                _options.UpdateChannel,
                _lastUpdateCheckUtc,
                _lastUpdatedUtc,
                _version is not null && File.Exists(_options.CurrentBinaryPath)
            );
        }
    }

    public async Task<string> GetExecutablePathAsync(CancellationToken cancellationToken)
    {
        await EnsureReadyAsync(cancellationToken);

        return _options.CurrentBinaryPath;
    }

    public async Task<YtDlpUpdateOutcome> UpdateAsync(CancellationToken cancellationToken)
    {
        await _updateLock.WaitAsync(cancellationToken);

        try
        {
            lock (_stateLock)
            {
                _lastUpdateCheckUtc = _timeProvider.GetUtcNow();
            }

            await EnsureReadyAsync(cancellationToken);

            var incomingPath = IncomingPath();
            string? version = null;

            try
            {
                await _downloader.DownloadAsync(
                    ResolveReleaseUri(),
                    incomingPath,
                    cancellationToken
                );
                SetExecutable(incomingPath);
                version =
                    await _validator.GetVersionAsync(incomingPath, cancellationToken)
                    ?? throw YtDlpException.InvalidResponse(
                        "The downloaded yt-dlp binary failed its --version check."
                    );

                if (string.Equals(version, GetStatus().Version, StringComparison.Ordinal))
                {
                    TryDeleteFile(incomingPath);

                    return new YtDlpUpdateOutcome(false, version);
                }

                var versionedPath = VersionedPath(version);
                File.Move(incomingPath, versionedPath, overwrite: true);
                ReplaceCurrent(versionedPath);

                lock (_stateLock)
                {
                    _version = version;
                    _lastUpdatedUtc = _timeProvider.GetUtcNow();
                }

                PruneVersions(versionedPath);
                _logger.LogInformation("yt-dlp updated to {Version}.", version);

                return new YtDlpUpdateOutcome(true, version);
            }
            catch
            {
                TryDeleteFile(incomingPath);
                throw;
            }
        }
        finally
        {
            _updateLock.Release();
        }
    }

    private async Task EnsureReadyAsync(CancellationToken cancellationToken)
    {
        if (GetStatus().IsReady)
        {
            return;
        }

        await _bootstrapLock.WaitAsync(cancellationToken);

        try
        {
            if (GetStatus().IsReady)
            {
                return;
            }

            var currentVersion = await _validator.GetVersionAsync(
                _options.CurrentBinaryPath,
                cancellationToken
            );

            if (currentVersion is not null)
            {
                lock (_stateLock)
                {
                    _version = currentVersion;
                }

                return;
            }

            await InstallInitialAsync(cancellationToken);
        }
        finally
        {
            _bootstrapLock.Release();
        }
    }

    private async Task InstallInitialAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_options.VersionsDirectory);
        Directory.CreateDirectory(_options.PluginsDirectory);

        var incomingPath = IncomingPath();

        try
        {
            await _downloader.DownloadAsync(ResolveReleaseUri(), incomingPath, cancellationToken);
            SetExecutable(incomingPath);

            var version =
                await _validator.GetVersionAsync(incomingPath, cancellationToken)
                ?? throw YtDlpException.InvalidResponse(
                    "The downloaded yt-dlp binary failed its --version check."
                );

            var versionedPath = VersionedPath(version);
            File.Move(incomingPath, versionedPath, overwrite: true);
            ReplaceCurrent(versionedPath);

            lock (_stateLock)
            {
                _version = version;
                _lastUpdatedUtc = _timeProvider.GetUtcNow();
            }

            PruneVersions(versionedPath);
            _logger.LogInformation(
                "yt-dlp {Version} installed from the {Channel} channel.",
                version,
                _options.UpdateChannel
            );
        }
        catch
        {
            TryDeleteFile(incomingPath);
            throw;
        }
    }

    private void ReplaceCurrent(string versionedPath)
    {
        Directory.CreateDirectory(_options.BinaryDirectory);

        var temporaryLink = _options.CurrentBinaryPath + ".tmp-" + Guid.NewGuid().ToString("N");

        TryDeleteFile(temporaryLink);

        try
        {
            var relativeTarget = Path.GetRelativePath(_options.BinaryDirectory, versionedPath);
            File.CreateSymbolicLink(temporaryLink, relativeTarget);
        }
        catch (Exception exception)
            when (exception
                    is IOException
                        or UnauthorizedAccessException
                        or PlatformNotSupportedException
            )
        {
            // Windows без Developer Mode: копия вместо симлинка. Указатель всё
            // равно подменяется одним rename, а процесс читает свой файл.
            File.Copy(versionedPath, temporaryLink, overwrite: true);
        }

        File.Move(temporaryLink, _options.CurrentBinaryPath, overwrite: true);
    }

    private void PruneVersions(string currentVersionPath)
    {
        try
        {
            var versions = Directory
                .EnumerateFiles(_options.VersionsDirectory, "yt-dlp-*")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .ToList();

            var keep = new HashSet<string>(StringComparer.Ordinal) { currentVersionPath };

            foreach (var version in versions)
            {
                if (keep.Count >= VersionsToKeep)
                {
                    break;
                }

                keep.Add(version);
            }

            foreach (var version in versions.Where(path => !keep.Contains(path)))
            {
                TryDeleteFile(version);
            }
        }
        catch (IOException exception)
        {
            _logger.LogWarning(exception, "Failed to prune old yt-dlp versions.");
        }
        catch (UnauthorizedAccessException exception)
        {
            _logger.LogWarning(exception, "Failed to prune old yt-dlp versions.");
        }
    }

    private Uri ResolveReleaseUri()
    {
        var repository = _options.UpdateChannel.Trim().ToLowerInvariant() switch
        {
            "nightly" => "yt-dlp/yt-dlp-nightly-builds",
            "master" => "yt-dlp/yt-dlp-master-builds",
            _ => "yt-dlp/yt-dlp",
        };

        var asset = ResolveAssetName(
            OperatingSystem.IsWindows() ? OSPlatform.Windows
                : OperatingSystem.IsMacOS() ? OSPlatform.OSX
                : OSPlatform.Linux,
            RuntimeInformation.ProcessArchitecture
        );

        return new Uri($"https://github.com/{repository}/releases/latest/download/{asset}");
    }

    internal static string ResolveAssetName(OSPlatform platform, Architecture architecture)
    {
        if (platform == OSPlatform.Windows)
        {
            return architecture == Architecture.X86 ? "yt-dlp_x86.exe" : "yt-dlp.exe";
        }

        if (platform == OSPlatform.OSX)
        {
            return "yt-dlp_macos";
        }

        return architecture switch
        {
            Architecture.Arm64 => "yt-dlp_linux_aarch64",
            Architecture.Arm => "yt-dlp_linux_armv7l",
            _ => "yt-dlp_linux",
        };
    }

    private string IncomingPath() =>
        Path.Combine(_options.VersionsDirectory, ".incoming-" + Guid.NewGuid().ToString("N"));

    private string VersionedPath(string version) =>
        Path.Combine(_options.VersionsDirectory, "yt-dlp-" + SanitizeVersion(version));

    private static string SanitizeVersion(string version)
    {
        var sanitized = new string(
            version
                .Trim()
                .Select(character =>
                    char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_'
                        ? character
                        : '-'
                )
                .ToArray()
        );

        return sanitized.Length == 0 ? "unknown" : sanitized;
    }

    private static void SetExecutable(string path)
    {
        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            File.SetUnixFileMode(
                path,
                UnixFileMode.UserRead
                    | UnixFileMode.UserWrite
                    | UnixFileMode.UserExecute
                    | UnixFileMode.GroupRead
                    | UnixFileMode.GroupExecute
                    | UnixFileMode.OtherRead
                    | UnixFileMode.OtherExecute
            );
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path) || new FileInfo(path).LinkTarget is not null)
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Временный файл уберёт следующая попытка.
        }
        catch (UnauthorizedAccessException)
        {
            // См. выше.
        }
    }
}
