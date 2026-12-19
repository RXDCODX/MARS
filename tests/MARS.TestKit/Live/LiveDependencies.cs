using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MARS.TestKit.Live;

/// <summary>
/// Проверки предпосылок живых тестов без Assert: тест сам вызывает Assert.Skip
/// с конкретной причиной, если зависимость недоступна.
/// </summary>
public static class LiveDependencies
{
    public static async Task<string?> CheckHttpReachableAsync(
        string url,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            using var response = await client.GetAsync(
                url,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken
            );

            return response.IsSuccessStatusCode
                ? null
                : $"HTTP {(int)response.StatusCode} for {url}.";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return $"{url} is unavailable: {exception.Message}";
        }
    }

    public static string? GetLiveYtDlpCookiesFile()
    {
        var path = Environment.GetEnvironmentVariable("MARS_LIVE_YTDLP_COOKIES_FILE");
        if (string.IsNullOrWhiteSpace(path))
        {
            path = Environment.GetEnvironmentVariable("YTDLP_COOKIES_FILE");
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var trimmed = path.Trim();

        return File.Exists(trimmed) ? Path.GetFullPath(trimmed) : null;
    }

    public static async Task<string?> WaitForYandexMusicPluginAsync(
        string binaryDirectory,
        CancellationToken cancellationToken = default
    )
    {
        var pluginsDirectory = Path.Combine(binaryDirectory, "yt-dlp-plugins");
        var deadline = DateTime.UtcNow.AddSeconds(30);

        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                if (
                    Directory.Exists(pluginsDirectory)
                    && Directory
                        .EnumerateFiles(pluginsDirectory)
                        .Any(file =>
                            Path.GetFileName(file)
                                .Contains("yandex", StringComparison.OrdinalIgnoreCase)
                        )
                )
                {
                    return null;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
        }

        return $"yt-dlp Yandex Music plugin was not installed in {pluginsDirectory} within 30 seconds.";
    }

    public static async Task<(string? Directory, string? Error)> EnsureYtDlpBinaryAsync(
        CancellationToken cancellationToken = default
    )
    {
        var platform =
            OperatingSystem.IsWindows() ? OSPlatform.Windows
            : OperatingSystem.IsMacOS() ? OSPlatform.OSX
            : OSPlatform.Linux;
        var asset =
            platform == OSPlatform.Windows
                ? (
                    RuntimeInformation.ProcessArchitecture == Architecture.X86
                        ? "yt-dlp_x86.exe"
                        : "yt-dlp.exe"
                )
            : platform == OSPlatform.OSX ? "yt-dlp_macos"
            : RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "yt-dlp_linux_aarch64"
            : "yt-dlp_linux";
        var directory = Path.Combine(
            Path.GetTempPath(),
            "mars-yt-dlp-live",
            $"{asset}-{RuntimeInformation.ProcessArchitecture}"
        );
        Directory.CreateDirectory(directory);
        var current = Path.Combine(directory, "current");

        if (File.Exists(current))
        {
            return (directory, null);
        }

        var incoming = current + ".incoming-" + Guid.NewGuid().ToString("N");

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
            using var response = await client.GetAsync(
                new Uri($"https://github.com/yt-dlp/yt-dlp/releases/latest/download/{asset}"),
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken
            );

            if (!response.IsSuccessStatusCode)
            {
                return (
                    null,
                    $"yt-dlp binary is unavailable: GitHub returned HTTP {(int)response.StatusCode} for {asset}."
                );
            }

            await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (
                var target = new FileStream(
                    incoming,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    81920,
                    useAsync: true
                )
            )
            {
                await source.CopyToAsync(target, cancellationToken);
            }

            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(
                    incoming,
                    UnixFileMode.UserRead
                        | UnixFileMode.UserWrite
                        | UnixFileMode.UserExecute
                        | UnixFileMode.GroupRead
                        | UnixFileMode.GroupExecute
                        | UnixFileMode.OtherRead
                        | UnixFileMode.OtherExecute
                );
            }

            File.Move(incoming, current, overwrite: true);
            return (directory, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
            when (exception is HttpRequestException or TaskCanceledException or IOException)
        {
            return (
                null,
                $"yt-dlp binary could not be downloaded from GitHub ({asset}): {exception.Message}"
            );
        }
        finally
        {
            if (File.Exists(incoming))
            {
                File.Delete(incoming);
            }
        }
    }

    public static async Task<string?> CheckExecutableAsync(
        string executable,
        string arguments,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = executable,
                    Arguments = arguments,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                },
            };

            if (!process.Start())
            {
                return $"{executable} could not be started.";
            }

            await process.WaitForExitAsync(cancellationToken);

            return process.ExitCode == 0
                ? null
                : $"{executable} exited with code {process.ExitCode}.";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return $"{executable} is unavailable: {exception.Message}";
        }
    }
}
