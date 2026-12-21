using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using static MARS.Shared.Constants.YouTube.YtDlpPluginInstallerConstants;

namespace MARS.YouTube.Infrastructure.YtDlp.Binaries;

public sealed class YtDlpPluginInstaller(
    IHttpClientFactory httpClientFactory,
    IOptions<YouTubeOptions> options,
    ILogger<YtDlpPluginInstaller> logger
) : IYtDlpPluginInstaller
{
    private const string PoTokenFileName = "bgutil-ytdlp-pot-provider.zip";
    private const string YandexMusicFileName = "yt-dlp-yandex-music.whl";

    public async Task EnsureInstalledAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (settings.HasPoTokenPluginUrl)
        {
            await EnsurePluginInstalledAsync(
                settings,
                settings.PoTokenPluginUrl,
                PoTokenFileName,
                "PO token plugin",
                cancellationToken
            );
        }

        if (settings.HasYandexMusicPluginUrl)
        {
            await EnsurePluginInstalledAsync(
                settings,
                settings.YandexMusicPluginUrl,
                YandexMusicFileName,
                "Yandex Music plugin",
                cancellationToken
            );
        }
    }

    private async Task EnsurePluginInstalledAsync(
        YouTubeOptions settings,
        string pluginUrl,
        string fileName,
        string pluginName,
        CancellationToken cancellationToken
    )
    {
        Directory.CreateDirectory(settings.PluginsDirectory);
        var targetPath = Path.Combine(settings.PluginsDirectory, fileName);

        if (File.Exists(targetPath) && new FileInfo(targetPath).Length > 0)
        {
            return;
        }

        var incomingPath = targetPath + ".incoming-" + Guid.NewGuid().ToString("N");

        try
        {
            var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.GetAsync(
                pluginUrl.Trim(),
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken
            );
            response.EnsureSuccessStatusCode();

            await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (
                var target = new FileStream(
                    incomingPath,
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

            if (new FileInfo(incomingPath).Length == 0)
            {
                throw new InvalidOperationException("Downloaded yt-dlp plugin archive is empty.");
            }

            File.Move(incomingPath, targetPath, overwrite: true);
            logger.LogInformation("yt-dlp {Plugin} installed at {Path}.", pluginName, targetPath);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Failed to install yt-dlp {Plugin} from {Url}; continuing without it.",
                pluginName,
                pluginUrl
            );
        }
        finally
        {
            try
            {
                if (File.Exists(incomingPath))
                {
                    File.Delete(incomingPath);
                }
            }
            catch (IOException)
            {
                // Временный файл мог не успеть создаться или уже удалён — это не ошибка установки.
            }
        }
    }
}
