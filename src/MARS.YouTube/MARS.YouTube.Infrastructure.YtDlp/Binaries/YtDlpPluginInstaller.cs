using MARS.YouTube.Application.Ports;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Infrastructure.YtDlp.Binaries;

public sealed class YtDlpPluginInstaller(
    IHttpClientFactory httpClientFactory,
    IOptions<YouTubeOptions> options,
    ILogger<YtDlpPluginInstaller> logger
) : IYtDlpPluginInstaller
{
    public const string HttpClientName = "MARS.YouTube.Plugin";
    private const string FileName = "bgutil-ytdlp-pot-provider.zip";

    public async Task EnsureInstalledAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (!settings.HasPoTokenPluginUrl)
        {
            return;
        }

        Directory.CreateDirectory(settings.PluginsDirectory);
        var targetPath = Path.Combine(settings.PluginsDirectory, FileName);

        if (File.Exists(targetPath) && new FileInfo(targetPath).Length > 0)
        {
            return;
        }

        var incomingPath = targetPath + ".incoming-" + Guid.NewGuid().ToString("N");

        try
        {
            var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.GetAsync(
                settings.PoTokenPluginUrl.Trim(),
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
            logger.LogInformation("yt-dlp PO token plugin installed at {Path}.", targetPath);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Failed to install yt-dlp PO token plugin from {Url}; continuing without it.",
                settings.PoTokenPluginUrl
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
