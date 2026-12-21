using System.Net;
using System.Net.Sockets;
using MARS.WaifuGacha.Application.Caching;
using static MARS.Shared.Constants.WaifuGacha.RouletteImageProxyServiceConstants;

namespace MARS.WaifuGacha.Host.Services;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class RouletteImageProxyService(
    IHttpClientFactory httpClientFactory,
    IRouletteImageCacheStore imageCacheStore
)
{
    private const int MaxImageBytes = 5 * 1024 * 1024;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private static readonly HashSet<string> AllowedExternalHosts = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "shikimori.one",
        "shikimori.io",
    };

    private static readonly HashSet<string> AllowedContentTypes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "image/jpeg",
        "image/png",
        "image/webp",
        "image/gif",
        "image/avif",
    };

    private readonly SemaphoreSlim _concurrency = new(4, 4);

    public async Task<ImageProxyResult> ProxyAsync(
        string? requestedUrl,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(requestedUrl))
        {
            throw new ImageProxyException(
                StatusCodes.Status400BadRequest,
                "Image URL is required."
            );
        }

        if (requestedUrl.Length > 2048)
        {
            throw new ImageProxyException(
                StatusCodes.Status400BadRequest,
                "Image URL is too long."
            );
        }

        if (requestedUrl.StartsWith("/", StringComparison.Ordinal))
        {
            throw new ImageProxyException(
                StatusCodes.Status400BadRequest,
                "Local image paths are not proxied."
            );
        }

        await _concurrency.WaitAsync(cancellationToken);
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken
            );
            timeoutCts.CancelAfter(Timeout);

            var canonicalUrl = CanonicalizeUrlString(requestedUrl);
            var cached = await imageCacheStore.GetAsync(canonicalUrl, timeoutCts.Token);
            if (cached is not null)
            {
                return new ImageProxyResult(cached.Bytes, cached.ContentType);
            }

            var targetUri = await BuildExternalTargetAsync(requestedUrl, timeoutCts.Token);
            var result = await DownloadAsync(targetUri, timeoutCts.Token);

            await imageCacheStore.SetAsync(
                CanonicalizeUrlString(targetUri.ToString()),
                new CachedImage(result.Bytes, result.ContentType),
                null,
                timeoutCts.Token
            );

            return result;
        }
        finally
        {
            _concurrency.Release();
        }
    }

    private async Task<Uri> BuildExternalTargetAsync(
        string requestedUrl,
        CancellationToken cancellationToken
    )
    {
        if (!Uri.TryCreate(requestedUrl, UriKind.Absolute, out var uri))
        {
            throw new ImageProxyException(StatusCodes.Status400BadRequest, "Invalid image URL.");
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new ImageProxyException(
                StatusCodes.Status400BadRequest,
                "Only HTTPS image URLs are allowed."
            );
        }

        if (!uri.IsDefaultPort)
        {
            throw new ImageProxyException(
                StatusCodes.Status400BadRequest,
                "Image URL port is not allowed."
            );
        }

        if (!string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new ImageProxyException(
                StatusCodes.Status400BadRequest,
                "Image URL is not allowed."
            );
        }

        uri = CanonicalizeShikimoriUri(uri);

        if (!AllowedExternalHosts.Contains(uri.Host))
        {
            throw new ImageProxyException(
                StatusCodes.Status403Forbidden,
                "Image host is not allowed."
            );
        }

        if (!IsAllowedImagePath(uri.AbsolutePath))
        {
            throw new ImageProxyException(
                StatusCodes.Status403Forbidden,
                "Image path is not allowed."
            );
        }

        await ValidateResolvedAddressesAsync(uri.Host, cancellationToken);
        return uri;
    }

    private static string CanonicalizeUrlString(string requestedUrl)
    {
        return requestedUrl.Replace(
            "shikimori.one",
            "shikimori.io",
            StringComparison.OrdinalIgnoreCase
        );
    }

    private static Uri CanonicalizeShikimoriUri(Uri uri)
    {
        if (!string.Equals(uri.Host, "shikimori.one", StringComparison.OrdinalIgnoreCase))
        {
            return uri;
        }

        var builder = new UriBuilder(uri) { Host = "shikimori.io" };
        return builder.Uri;
    }

    private static bool IsAllowedImagePath(string path) =>
        path.StartsWith("/system/characters/", StringComparison.Ordinal)
        || string.Equals(
            path,
            "/assets/globals/missing_original.jpg",
            StringComparison.OrdinalIgnoreCase
        );

    private async Task ValidateResolvedAddressesAsync(
        string host,
        CancellationToken cancellationToken
    )
    {
        IPAddress[] addresses;
        try
        {
            addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
        }
        catch
        {
            throw new ImageProxyException(
                StatusCodes.Status502BadGateway,
                "Image host could not be resolved."
            );
        }

        if (addresses.Length == 0 || addresses.Any(IsDisallowedAddress))
        {
            throw new ImageProxyException(
                StatusCodes.Status403Forbidden,
                "Image host is not allowed."
            );
        }
    }

    private static bool IsDisallowedAddress(IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast)
            {
                return true;
            }

            if (address.Equals(IPAddress.IPv6Any) || address.Equals(IPAddress.IPv6Loopback))
            {
                return true;
            }
        }

        var bytes = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            if (bytes[0] is 10 or 127)
            {
                return true;
            }

            if (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
            {
                return true;
            }

            if (bytes[0] == 192 && bytes[1] == 168)
            {
                return true;
            }

            if (bytes[0] == 169 && bytes[1] == 254)
            {
                return true;
            }

            if (bytes[0] == 0)
            {
                return true;
            }
        }

        return false;
    }

    private async Task<ImageProxyResult> DownloadAsync(Uri uri, CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(HttpClientName);
        client.Timeout = Timeout;

        Uri currentUri = uri;
        for (var redirectCount = 0; redirectCount < 3; redirectCount++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, currentUri);
            request.Headers.TryAddWithoutValidation("Accept", "image/*");

            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken
            );

            if (
                response.StatusCode
                is HttpStatusCode.Moved
                    or HttpStatusCode.Redirect
                    or HttpStatusCode.RedirectMethod
                    or HttpStatusCode.TemporaryRedirect
                    or HttpStatusCode.PermanentRedirect
            )
            {
                if (response.Headers.Location is null)
                {
                    throw new ImageProxyException(
                        StatusCodes.Status502BadGateway,
                        "Image redirect is invalid."
                    );
                }

                var redirectUri = response.Headers.Location.IsAbsoluteUri
                    ? response.Headers.Location
                    : new Uri(currentUri, response.Headers.Location);

                redirectUri = CanonicalizeShikimoriUri(redirectUri);

                if (
                    !string.Equals(
                        redirectUri.Scheme,
                        Uri.UriSchemeHttps,
                        StringComparison.OrdinalIgnoreCase
                    )
                    || !AllowedExternalHosts.Contains(redirectUri.Host)
                    || !IsAllowedImagePath(redirectUri.AbsolutePath)
                )
                {
                    throw new ImageProxyException(
                        StatusCodes.Status403Forbidden,
                        "Image redirect is not allowed."
                    );
                }

                await ValidateResolvedAddressesAsync(redirectUri.Host, cancellationToken);
                currentUri = redirectUri;
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new ImageProxyException(
                    StatusCodes.Status502BadGateway,
                    $"Image request failed with {(int)response.StatusCode}."
                );
            }

            var contentType = (response.Content.Headers.ContentType?.MediaType ?? string.Empty)
                .Trim()
                .ToLowerInvariant();
            if (!AllowedContentTypes.Contains(contentType))
            {
                throw new ImageProxyException(
                    StatusCodes.Status415UnsupportedMediaType,
                    "Image content type is not allowed."
                );
            }

            if (
                response.Content.Headers.ContentLength is long contentLength
                && contentLength > MaxImageBytes
            )
            {
                throw new ImageProxyException(
                    StatusCodes.Status413PayloadTooLarge,
                    "Image is too large."
                );
            }

            using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var destination = new MemoryStream();
            var buffer = new byte[81920];
            var total = 0;
            while (true)
            {
                var read = await source.ReadAsync(
                    buffer.AsMemory(0, buffer.Length),
                    cancellationToken
                );
                if (read == 0)
                {
                    break;
                }

                total += read;
                if (total > MaxImageBytes)
                {
                    throw new ImageProxyException(
                        StatusCodes.Status413PayloadTooLarge,
                        "Image is too large."
                    );
                }

                await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }

            var bytes = destination.ToArray();
            if (!HasValidImageMagicBytes(contentType, bytes))
            {
                throw new ImageProxyException(
                    StatusCodes.Status415UnsupportedMediaType,
                    "Image content is not valid."
                );
            }

            return new ImageProxyResult(bytes, contentType);
        }

        throw new ImageProxyException(StatusCodes.Status502BadGateway, "Too many image redirects.");
    }

    private static bool HasValidImageMagicBytes(string contentType, byte[] bytes)
    {
        if (bytes.Length < 4)
        {
            return false;
        }

        return contentType switch
        {
            "image/jpeg" => bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            "image/png" => bytes.Length >= 8
                && bytes[0] == 0x89
                && bytes[1] == 0x50
                && bytes[2] == 0x4E
                && bytes[3] == 0x47
                && bytes[4] == 0x0D
                && bytes[5] == 0x0A
                && bytes[6] == 0x1A
                && bytes[7] == 0x0A,
            "image/gif" => bytes[0] == (byte)'G'
                && bytes[1] == (byte)'I'
                && bytes[2] == (byte)'F'
                && bytes[3] == (byte)'8',
            "image/webp" => bytes.Length >= 12
                && bytes[0] == (byte)'R'
                && bytes[1] == (byte)'I'
                && bytes[2] == (byte)'F'
                && bytes[3] == (byte)'F'
                && bytes[8] == (byte)'W'
                && bytes[9] == (byte)'E'
                && bytes[10] == (byte)'B'
                && bytes[11] == (byte)'P',
            "image/avif" => bytes.Length >= 12
                && bytes[4] == (byte)'f'
                && bytes[5] == (byte)'t'
                && bytes[6] == (byte)'y'
                && bytes[7] == (byte)'p',
            _ => false,
        };
    }
}
