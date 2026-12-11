using MARS.MediaStorage.Application.YouTubeCache;
using Microsoft.AspNetCore.Mvc;

namespace MARS.MediaStorage.Api.Rest.Controllers;

/// <summary>
/// Публичная отдача предварительно загруженного YouTube-медиа из памяти.
/// </summary>
/// <remarks>
/// Авторизации здесь сознательно нет: ссылку получает браузер и проигрывает её
/// напрямую. Адрес кеша относительный — origin подставляет Gateway. Range
/// обрабатывает MVC, файл при этом не копируется целиком. Имя файла несёт
/// реальный контейнер: <c>audio.m4a</c>, <c>audio.webm</c>, <c>video.mp4</c>,
/// иначе браузер получал бы MIME, не совпадающий с содержимым.
/// </remarks>
[ApiController]
[Route("api/MediaStorage/cache")]
public sealed class YouTubeCacheController(IYouTubeMediaCache cache) : ControllerBase
{
    private const string CacheControlValue = "public,max-age=86400";

    private static readonly string[] AllowedExtensions = ["m4a", "mp4", "webm", "mkv", "opus"];

    [HttpGet("{videoId}/{fileName}")]
    public async Task<IActionResult> GetMedia(
        string videoId,
        string fileName,
        CancellationToken cancellationToken
    )
    {
        if (!IsValidVideoId(videoId))
        {
            return BadRequest(new { error = "Некорректный идентификатор видео." });
        }

        if (!TryParseFileName(fileName, out var mediaKind))
        {
            return BadRequest(
                new { error = "Ожидается audio|video с расширением m4a, mp4, webm, mkv или opus." }
            );
        }

        var media = await cache.OpenMediaAsync(videoId, mediaKind, cancellationToken);
        if (media is null)
        {
            return NotFound();
        }

        // Старый audio.m4a не должен отдавать webm: расширение в запросе
        // обязано совпасть с фактическим контейнером.
        if (!string.Equals(media.FileName, fileName, StringComparison.OrdinalIgnoreCase))
        {
            await media.Stream.DisposeAsync();
            return NotFound();
        }

        Response.Headers.CacheControl = CacheControlValue;
        Response.Headers.ETag =
            $"\"{videoId}-{YouTubeCachePaths.KindName(mediaKind)}-{media.Length}\"";

        return File(media.Stream, media.ContentType, enableRangeProcessing: true);
    }

    private static bool TryParseFileName(string fileName, out YouTubeMediaKind mediaKind)
    {
        mediaKind = default;

        var separator = fileName.IndexOf('.');
        if (separator <= 0 || separator == fileName.Length - 1)
        {
            return false;
        }

        var name = fileName[..separator];
        var extension = fileName[(separator + 1)..].ToLowerInvariant();

        if (!AllowedExtensions.Contains(extension))
        {
            return false;
        }

        if (string.Equals(name, "video", StringComparison.OrdinalIgnoreCase))
        {
            mediaKind = YouTubeMediaKind.Video;
            return true;
        }

        if (string.Equals(name, "audio", StringComparison.OrdinalIgnoreCase))
        {
            mediaKind = YouTubeMediaKind.Audio;
            return true;
        }

        return false;
    }

    private static bool IsValidVideoId(string videoId) =>
        !string.IsNullOrWhiteSpace(videoId)
        && videoId.Length <= 64
        && videoId.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '_' or '-'
        );
}
