using MARS.MediaStorage.Application.YouTubeCache;
using Microsoft.AspNetCore.Mvc;

namespace MARS.MediaStorage.Api.Rest.Controllers;

/// <summary>
/// Публичная отдача предварительно загруженного YouTube-медиа из памяти.
/// </summary>
/// <remarks>
/// Авторизации здесь сознательно нет: ссылку получает браузер и проигрывает её
/// напрямую. Адрес кеша относительный — origin подставляет Gateway. Range
/// обрабатывает MVC, файл при этом не копируется целиком.
/// </remarks>
[ApiController]
[Route("api/MediaStorage/cache")]
public sealed class YouTubeCacheController(IYouTubeMediaCache cache) : ControllerBase
{
    private const string CacheControlValue = "public,max-age=86400";

    [HttpGet("{videoId}/{kind}")]
    public async Task<IActionResult> GetMedia(
        string videoId,
        string kind,
        CancellationToken cancellationToken
    )
    {
        if (!IsValidVideoId(videoId))
        {
            return BadRequest(new { error = "Некорректный идентификатор видео." });
        }

        if (!TryParseKind(kind, out var mediaKind))
        {
            return BadRequest(new { error = "Вид медиа должен быть video или audio." });
        }

        var media = await cache.OpenMediaAsync(videoId, mediaKind, cancellationToken);
        if (media is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = CacheControlValue;
        Response.Headers.ETag =
            $"\"{videoId}-{YouTubeCachePaths.KindName(mediaKind)}-{media.Length}\"";

        return File(media.Stream, media.ContentType, enableRangeProcessing: true);
    }

    private static bool TryParseKind(string kind, out YouTubeMediaKind mediaKind)
    {
        if (string.Equals(kind, "video", StringComparison.OrdinalIgnoreCase))
        {
            mediaKind = YouTubeMediaKind.Video;
            return true;
        }

        if (string.Equals(kind, "audio", StringComparison.OrdinalIgnoreCase))
        {
            mediaKind = YouTubeMediaKind.Audio;
            return true;
        }

        mediaKind = default;
        return false;
    }

    private static bool IsValidVideoId(string videoId) =>
        !string.IsNullOrWhiteSpace(videoId)
        && videoId.Length <= 64
        && videoId.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '_' or '-'
        );
}
