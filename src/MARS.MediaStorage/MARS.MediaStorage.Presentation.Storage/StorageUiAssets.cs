using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static MARS.Shared.Constants.MediaStorage.StorageUiAssetsConstants;

namespace MARS.MediaStorage.Presentation.Storage;

/// <summary>
/// Раздаёт CSS и JavaScript страницы хранилища из ресурсов сборки.
/// </summary>
/// <remarks>
/// Static web assets RCL здесь не подходят: в контейнере <c>/app/wwwroot</c> —
/// это bind-mount медиа-репозитория, который перекрывает опубликованные
/// <c>wwwroot/_content/**</c>. Браузер получал 404 на <c>storage-ui.css</c> и
/// <c>storage-ui.js</c>, и страница приходила без оформления. Манифест
/// <c>ManifestEmbeddedFileProvider</c> потребовал бы отдельного NuGet-пакета,
/// поэтому файлы отдаются небольшим endpoint'ом с ETag: содержимое читается из
/// сборки и от смонтированного каталога не зависит.
/// </remarks>
public static class StorageUiAssets
{
    private static readonly Dictionary<string, string> ContentTypes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ["storage-ui.css"] = "text/css; charset=utf-8",
        ["storage-ui.js"] = "text/javascript; charset=utf-8",
        ["favicon.svg"] = "image/svg+xml",
        ["favicon-32.png"] = "image/png",
        ["apple-touch-icon.png"] = "image/png",
    };

    private static readonly Dictionary<string, string> ResourceNames = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ["storage-ui.css"] = "MARS.MediaStorage.Presentation.Storage.wwwroot.storage-ui.css",
        ["storage-ui.js"] = "MARS.MediaStorage.Presentation.Storage.wwwroot.storage-ui.js",
        ["favicon.svg"] = "MARS.MediaStorage.Presentation.Storage.wwwroot.favicon.svg",
        ["favicon-32.png"] = "MARS.MediaStorage.Presentation.Storage.wwwroot.favicon-32.png",
        ["apple-touch-icon.png"] =
            "MARS.MediaStorage.Presentation.Storage.wwwroot.apple-touch-icon.png",
    };

    private static readonly ConcurrentDictionary<string, StorageUiAsset> Cache = new(
        StringComparer.OrdinalIgnoreCase
    );

    /// <summary>Подключает раздачу файлов страницы хранилища.</summary>
    public static IEndpointRouteBuilder MapStorageUiAssets(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapGet(
            $"{RequestPath}/{{fileName}}",
            static (string fileName, HttpContext context) =>
            {
                if (!ContentTypes.TryGetValue(fileName, out var contentType))
                {
                    return Results.NotFound();
                }

                if (!Cache.TryGetValue(fileName, out var asset))
                {
                    asset = LoadAsset(fileName);
                    if (asset is null)
                    {
                        // Ресурс не попал в сборку — это ошибка сборки, а не
                        // повод кэшировать «пусто» и прятать её.
                        return Results.NotFound();
                    }

                    Cache.TryAdd(fileName, asset);
                }

                context.Response.Headers.CacheControl = "no-cache";
                if (IsNotModified(context.Request, asset.ETag))
                {
                    context.Response.GetTypedHeaders().ETag = new(asset.ETag);
                    return Results.StatusCode(StatusCodes.Status304NotModified);
                }

                context.Response.GetTypedHeaders().ETag = new(asset.ETag);
                return Results.Bytes(asset.Content, contentType);
            }
        );

        return endpoints;
    }

    private static bool IsNotModified(HttpRequest request, string etag) =>
        request.Headers.IfNoneMatch is { Count: > 0 } conditions
        && conditions.Any(value => string.Equals(value, etag, StringComparison.Ordinal));

    private static StorageUiAsset? LoadAsset(string fileName)
    {
        var assembly = typeof(StorageUiAssets).Assembly;
        if (!ResourceNames.TryGetValue(fileName, out var resourceName))
        {
            return null;
        }

        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var content = buffer.ToArray();
        var hash = SHA256.HashData(content);
        return new StorageUiAsset(content, $"\"{Convert.ToHexStringLower(hash)[..32]}\"");
    }

    private sealed record StorageUiAsset(byte[] Content, string ETag);
}
