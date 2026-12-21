using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Contracts.YouTube.Rest;
using MARS.YouTube.Api.Rest.Filters;
using MARS.YouTube.Application.Models;
using MARS.YouTube.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MARS.YouTube.Api.Rest.Controllers;

/// <summary>
/// REST/JSON шлюз к yt-dlp. Единственная точка работы с YouTube для остальных
/// сервисов MARS.
/// </summary>
[ApiController]
[Route("api/YouTube")]
[Authorize(Policy = ServiceAuthExtensionsConstants.PolicyName)]
[YtDlpExceptionFilter]
public sealed class YouTubeController(IYouTubeService youtube) : ControllerBase
{
    private const int MaxHeightMin = 144;
    private const int MaxHeightMax = 4320;

    [HttpGet("search")]
    public async Task<ActionResult<IReadOnlyList<YouTubeSearchItemDto>>> Search(
        [FromQuery] string? query,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return InvalidRequest("query is required");
        }

        var items = await youtube.SearchAsync(query, limit, cancellationToken);

        return Ok(items);
    }

    [HttpGet("videos/{videoId}")]
    public async Task<ActionResult<YouTubeVideoDto>> GetVideo(
        string videoId,
        CancellationToken cancellationToken = default
    )
    {
        if (!IsValidVideoId(videoId))
        {
            return InvalidRequest("videoId is invalid");
        }

        var video = await youtube.GetVideoAsync(videoId, cancellationToken);

        return Ok(video);
    }

    [HttpGet("videos/{videoId}/formats")]
    public async Task<ActionResult<YouTubeFormatsDto>> GetFormats(
        string videoId,
        CancellationToken cancellationToken = default
    )
    {
        if (!IsValidVideoId(videoId))
        {
            return InvalidRequest("videoId is invalid");
        }

        var formats = await youtube.GetFormatsAsync(videoId, cancellationToken);

        return Ok(formats);
    }

    [HttpGet("videos/{videoId}/file")]
    public async Task<IActionResult> GetFile(
        string videoId,
        [FromQuery] string? kind = "audio",
        [FromQuery] int maxHeight = 1080,
        [FromQuery] string? formatId = null,
        [FromQuery] bool withAudio = false,
        CancellationToken cancellationToken = default
    )
    {
        if (!IsValidVideoId(videoId))
        {
            return InvalidRequest("videoId is invalid");
        }

        var downloadKind = ParseKind(kind);

        if (downloadKind is null)
        {
            return InvalidRequest("kind must be 'audio' or 'video'");
        }

        if (maxHeight is < MaxHeightMin or > MaxHeightMax)
        {
            return InvalidRequest($"maxHeight must be between {MaxHeightMin} and {MaxHeightMax}");
        }

        var media = await youtube.DownloadAsync(
            videoId,
            downloadKind.Value,
            maxHeight,
            string.IsNullOrWhiteSpace(formatId) ? null : formatId.Trim(),
            withAudio,
            cancellationToken
        );

        return StreamMedia(media);
    }

    [HttpGet("media")]
    public async Task<ActionResult<YtDlpMediaDto>> ResolveMedia(
        [FromQuery] string? url,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return InvalidRequest("url is required");
        }

        var media = await youtube.ResolveMediaAsync(url, cancellationToken);

        return Ok(media);
    }

    [HttpGet("media/playlist")]
    public async Task<ActionResult<IReadOnlyList<YtDlpPlaylistItemDto>>> ResolveMediaPlaylist(
        [FromQuery] string? url,
        [FromQuery] int limit = 200,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return InvalidRequest("url is required");
        }

        var items = await youtube.ResolveMediaPlaylistAsync(url, limit, cancellationToken);

        return Ok(items);
    }

    [HttpGet("media/file")]
    public async Task<IActionResult> GetMediaFile(
        [FromQuery] string? url,
        [FromQuery] string? kind = "audio",
        [FromQuery] int maxHeight = 1080,
        [FromQuery] string? formatId = null,
        [FromQuery] bool withAudio = false,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return InvalidRequest("url is required");
        }

        var downloadKind = ParseKind(kind);

        if (downloadKind is null)
        {
            return InvalidRequest("kind must be 'audio' or 'video'");
        }

        if (maxHeight is < MaxHeightMin or > MaxHeightMax)
        {
            return InvalidRequest($"maxHeight must be between {MaxHeightMin} and {MaxHeightMax}");
        }

        var media = await youtube.DownloadMediaAsync(
            url,
            downloadKind.Value,
            maxHeight,
            string.IsNullOrWhiteSpace(formatId) ? null : formatId.Trim(),
            withAudio,
            cancellationToken
        );

        return StreamMedia(media);
    }

    [HttpGet("playlists/search")]
    public async Task<ActionResult<IReadOnlyList<YouTubePlaylistItemDto>>> SearchPlaylists(
        [FromQuery] string? query,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return InvalidRequest("query is required");
        }

        var items = await youtube.SearchPlaylistsAsync(query, limit, cancellationToken);

        return Ok(items);
    }

    [HttpGet("playlists/videos")]
    public async Task<ActionResult<IReadOnlyList<YouTubeSearchItemDto>>> GetPlaylistVideos(
        [FromQuery] string? url,
        [FromQuery] int limit = 200,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return InvalidRequest("url is required");
        }

        var items = await youtube.GetPlaylistVideosAsync(url, limit, cancellationToken);

        return Ok(items);
    }

    [HttpGet("status")]
    public ActionResult<YouTubeStatusDto> GetStatus() => Ok(youtube.GetStatus());

    private IActionResult StreamMedia(YouTubeMediaFile media)
    {
        FileStream stream;

        try
        {
            stream = new FileStream(
                media.FilePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 64 * 1024,
                FileOptions.Asynchronous | FileOptions.SequentialScan | FileOptions.DeleteOnClose
            );
        }
        catch
        {
            TryDeleteDirectory(media.DirectoryPath);
            throw;
        }

        // FileStreamResult не закрывает поток сам, поэтому DeleteOnClose сработает
        // только после явного Dispose. Ответ уже записан к этому моменту.
        var directory = media.DirectoryPath;
        Response.OnCompleted(() =>
        {
            try
            {
                stream.Dispose();
            }
            catch (IOException)
            {
                // Клиент оборвал соединение: файл всё равно надо убрать.
            }

            TryDeleteDirectory(directory);

            return Task.CompletedTask;
        });

        Response.Headers["X-YouTube-Video-Id"] = media.VideoId;
        Response.Headers["X-YouTube-Format-Id"] = media.FormatId;
        Response.Headers["X-YouTube-Title"] = Uri.EscapeDataString(media.Title);

        var fileName =
            SanitizeFileName(media.Title) + Path.GetExtension(media.FilePath).ToLowerInvariant();

        return File(stream, media.ContentType, fileName, enableRangeProcessing: true);
    }

    private ObjectResult InvalidRequest(string detail)
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Invalid YouTube request",
            Detail = detail,
            Instance = Request.Path,
        };
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;

        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = { "application/problem+json" },
        };
    }

    private static YouTubeDownloadKind? ParseKind(string? kind) =>
        kind?.Trim().ToLowerInvariant() switch
        {
            null or "" or "audio" => YouTubeDownloadKind.Audio,
            "video" => YouTubeDownloadKind.Video,
            _ => null,
        };

    private static bool IsValidVideoId(string? videoId) =>
        !string.IsNullOrWhiteSpace(videoId)
        && videoId.Length == 11
        && videoId.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_'
        );

    private static string SanitizeFileName(string title)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = new string(
            title
                .Where(character => !invalid.Contains(character) && !char.IsControl(character))
                .ToArray()
        ).Trim();

        if (sanitized.Length > 100)
        {
            sanitized = sanitized[..100];
        }

        return sanitized.Length == 0 ? "youtube" : sanitized;
    }

    private static void TryDeleteDirectory(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Каталог уже удалён или занят другим запросом.
        }
        catch (UnauthorizedAccessException)
        {
            // Уборка не должна менять результат уже сформированного ответа.
        }
    }
}
