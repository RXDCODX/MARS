using MARS.Shared.Constants.Twitch;
using Microsoft.Extensions.Logging;

namespace MARS.Twitch.Infrastructure.Services.Emotes;

internal sealed class EmoteImageDownloader(
    IHttpClientFactory httpClientFactory,
    ILogger<EmoteImageDownloader> logger
) : IEmoteImageDownloader
{
    public async Task<DownloadedEmoteImage?> DownloadAsync(
        IReadOnlyList<string> imageUrls,
        CancellationToken cancellationToken
    )
    {
        if (imageUrls.Count == 0)
        {
            return null;
        }

        using var client = httpClientFactory.CreateClient(EmoteProviderConstants.HttpClientName);

        foreach (var url in imageUrls.Where(IsHttpUrl).Distinct(StringComparer.Ordinal))
        {
            try
            {
                using var response = await client.GetAsync(
                    url,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken
                );
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogDebug(
                        "Emote image {Url} returned {StatusCode}",
                        url,
                        (int)response.StatusCode
                    );
                    continue;
                }

                var mediaType = response.Content.Headers.ContentType?.MediaType;
                if (
                    string.IsNullOrWhiteSpace(mediaType)
                    || !mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                )
                {
                    logger.LogDebug(
                        "Emote image {Url} has unsupported content type {ContentType}",
                        url,
                        mediaType
                    );
                    continue;
                }

                if (response.Content.Headers.ContentLength > EmoteProviderConstants.MaxImageBytes)
                {
                    logger.LogDebug("Emote image {Url} is too large", url);
                    continue;
                }

                await using var stream = await response.Content.ReadAsStreamAsync(
                    cancellationToken
                );
                using var buffer = new MemoryStream();
                var chunk = new byte[81_920];
                var overflow = false;

                while (true)
                {
                    var read = await stream.ReadAsync(chunk, cancellationToken);
                    if (read == 0)
                    {
                        break;
                    }

                    if (buffer.Length + read > EmoteProviderConstants.MaxImageBytes)
                    {
                        overflow = true;
                        break;
                    }

                    buffer.Write(chunk, 0, read);
                }

                if (overflow || buffer.Length == 0)
                {
                    logger.LogDebug("Emote image {Url} is empty or exceeds size limit", url);
                    continue;
                }

                return new DownloadedEmoteImage(buffer.ToArray(), mediaType.ToLowerInvariant());
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
                when (ex is HttpRequestException or TaskCanceledException or IOException)
            {
                logger.LogDebug(ex, "Failed to download emote image {Url}", url);
            }
        }

        return null;
    }

    private static bool IsHttpUrl(string? url) =>
        !string.IsNullOrWhiteSpace(url)
        && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
}
