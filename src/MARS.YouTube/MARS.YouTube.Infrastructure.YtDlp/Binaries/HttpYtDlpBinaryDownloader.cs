using Microsoft.Extensions.Http;
using static MARS.Shared.Constants.YouTube.HttpYtDlpBinaryDownloaderConstants;

namespace MARS.YouTube.Infrastructure.YtDlp.Binaries;

/// <summary>
/// Скачивает релизный файл yt-dlp через <see cref="IHttpClientFactory"/>:
/// HTTPS_PROXY и остальные стандартные настройки применяются автоматически.
/// </summary>
public sealed class HttpYtDlpBinaryDownloader(IHttpClientFactory httpClientFactory)
    : IYtDlpBinaryDownloader
{
    public async Task DownloadAsync(
        Uri source,
        string destinationPath,
        CancellationToken cancellationToken
    )
    {
        var client = httpClientFactory.CreateClient(HttpClientName);

        using var response = await client.GetAsync(
            source,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken
        );
        response.EnsureSuccessStatusCode();

        var directory = Path.GetDirectoryName(destinationPath);

        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var sourceStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var target = new FileStream(
            destinationPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            FileOptions.Asynchronous
        );

        await sourceStream.CopyToAsync(target, cancellationToken);
    }
}
