using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using Microsoft.AspNetCore.Mvc;

namespace MARS.SoundRequest.Api.Controllers;

/// <summary>
/// Публичная отдача закешированного YouTube-медиа из памяти/БД.
/// </summary>
[ApiController]
[Route("api/SoundRequest/cache")]
public sealed class YouTubeCacheController(IYouTubeMediaCache cache) : ControllerBase
{
    private const string CacheControlValue = "public,max-age=86400";

    private static readonly string[] AllowedExtensions =
    [
        "m4a",
        "mp4",
        "webm",
        "mkv",
        "opus",
        "mp3",
        "flac",
    ];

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
                new
                {
                    error = "Ожидается audio|video с расширением m4a, mp4, webm, mkv, opus, mp3 или flac.",
                }
            );
        }

        var media = await cache.OpenMediaAsync(videoId, mediaKind, cancellationToken);
        if (media is null)
        {
            return NotFound();
        }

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
