using System.Net;
using System.Text.Json;
using MARS.Shared.Contracts.YouTube.Rest;
using Microsoft.Extensions.Options;

namespace MARS.Platform.Infrastructure.YouTube;

/// <summary>
/// Реализация <see cref="IYouTubeApi"/> поверх REST-сервиса <c>MARS.YouTube</c>
/// (yt-dlp). Скачивание, выбор форматов и работу с сетью делает сервис; клиент
/// только передаёт параметры и разбирает JSON.
/// </summary>
public sealed class YtDlpYouTubeApi(HttpClient httpClient, IOptions<YouTubeClientOptions> options)
    : IYouTubeApi,
        IYtDlpMediaApi
{
    /// <summary>Имя именованного <see cref="HttpClient"/> в DI.</summary>
    private const string HttpClientName = "mars-youtube";

    private const int PlaylistVideosLimit = 200;
    private const int MaxDetailLength = 300;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<YouTubePlaylistInfo>> SearchPlaylistsAsync(
        string query,
        CancellationToken cancellationToken = default
    )
    {
        var limit = options.Value.EffectiveSearchLimit;
        var items = await GetJsonAsync<IReadOnlyList<YouTubePlaylistItemDto>>(
            $"api/YouTube/playlists/search?query={Uri.EscapeDataString(query)}&limit={limit}",
            cancellationToken
        );

        return
        [
            .. items.Select(item => new YouTubePlaylistInfo(
                item.PlaylistId,
                item.Title,
                item.Author
            )),
        ];
    }

    public async Task<IReadOnlyList<YouTubeVideoInfo>> SearchVideosAsync(
        string query,
        int maxResults,
        CancellationToken cancellationToken = default
    )
    {
        if (maxResults <= 0)
        {
            return [];
        }

        var items = await GetJsonAsync<IReadOnlyList<YouTubeSearchItemDto>>(
            $"api/YouTube/search?query={Uri.EscapeDataString(query)}&limit={maxResults}",
            cancellationToken
        );

        return [.. items.Select(Map)];
    }

    public async Task<IReadOnlyList<YouTubeVideoInfo>> GetPlaylistVideosAsync(
        string playlistUrl,
        CancellationToken cancellationToken = default
    )
    {
        var items = await GetJsonAsync<IReadOnlyList<YouTubeSearchItemDto>>(
            $"api/YouTube/playlists/videos?url={Uri.EscapeDataString(playlistUrl)}&limit={PlaylistVideosLimit}",
            cancellationToken
        );

        return [.. items.Take(PlaylistVideosLimit).Select(Map)];
    }

    public async Task<YouTubeVideoInfo?> GetVideoAsync(
        string videoUrlOrId,
        CancellationToken cancellationToken = default
    )
    {
        YouTubeVideoInfo? result = null;

        if (YouTubeVideoId.TryExtract(videoUrlOrId, out var videoId))
        {
            using var response = await httpClient.GetAsync(
                $"api/YouTube/videos/{Uri.EscapeDataString(videoId)}",
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken
            );

            if (response.StatusCode != HttpStatusCode.NotFound)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                EnsureSuccess(response, body);

                var video =
                    JsonSerializer.Deserialize<YouTubeVideoDto>(body, JsonOptions)
                    ?? throw new InvalidOperationException(
                        "MARS.YouTube returned an empty video payload."
                    );

                result = new YouTubeVideoInfo(
                    video.VideoId,
                    video.Url,
                    video.Title,
                    video.Author,
                    TimeSpan.FromSeconds(video.DurationSeconds),
                    video.ThumbnailUrl
                );
            }
        }

        return result;
    }

    public async Task<IReadOnlyList<YouTubeAudioStream>> GetAudioStreamsAsync(
        string videoId,
        CancellationToken cancellationToken = default
    )
    {
        var formats = await GetFormatsAsync(videoId, cancellationToken);

        return
        [
            .. formats.Audio.Select(format => new YouTubeAudioStream(
                format.FormatId,
                format.Container,
                (long)format.BitsPerSecond,
                format.IsAudioOnly
            )),
        ];
    }

    public async Task<IReadOnlyList<YouTubeVideoStream>> GetVideoStreamsAsync(
        string videoId,
        CancellationToken cancellationToken = default
    )
    {
        var formats = await GetFormatsAsync(videoId, cancellationToken);

        return
        [
            .. formats.Video.Select(format => new YouTubeVideoStream(
                format.FormatId,
                format.Container,
                format.Width,
                format.Height,
                (long)format.BitsPerSecond,
                format.HasAudio
            )),
        ];
    }

    public async Task DownloadAsync(
        string videoId,
        YouTubeAudioStream stream,
        string filePath,
        CancellationToken cancellationToken = default
    )
    {
        await DownloadToFileAsync(
            BuildFileUrl(videoId, "audio", stream.FormatId),
            filePath,
            cancellationToken
        );
    }

    public async Task<YouTubeResolvedMedia?> ResolveAsync(
        string url,
        CancellationToken cancellationToken = default
    )
    {
        using var response = await httpClient.GetAsync(
            $"api/YouTube/media?url={Uri.EscapeDataString(url)}",
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken
        );

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        EnsureSuccess(response, body);

        var media =
            JsonSerializer.Deserialize<YtDlpMediaDto>(body, JsonOptions)
            ?? throw new InvalidOperationException("MARS.YouTube returned an empty media payload.");

        return Map(media);
    }

    public async Task<IReadOnlyList<YouTubeResolvedMedia>> ResolvePlaylistAsync(
        string url,
        CancellationToken cancellationToken = default
    )
    {
        var items = await GetJsonAsync<IReadOnlyList<YtDlpPlaylistItemDto>>(
            $"api/YouTube/media/playlist?url={Uri.EscapeDataString(url)}",
            cancellationToken
        );

        return [.. items.Select(Map)];
    }

    public async Task<YouTubeDownloadedAudio> DownloadAudioAsync(
        string url,
        string filePath,
        CancellationToken cancellationToken = default
    )
    {
        var downloaded = await DownloadToFileAsync(
            $"api/YouTube/media/file?url={Uri.EscapeDataString(url)}&kind=audio",
            filePath,
            cancellationToken
        );

        return new YouTubeDownloadedAudio(downloaded.Container, downloaded.FormatId);
    }

    public async Task<string?> DownloadVideoAsync(
        string videoId,
        YouTubeVideoStream stream,
        string filePath,
        CancellationToken cancellationToken = default
    )
    {
        var downloaded = await DownloadToFileAsync(
            BuildFileUrl(videoId, "video", stream.FormatId, withAudio: !stream.HasAudio),
            filePath,
            cancellationToken
        );

        return downloaded.Container;
    }

    private async Task<YouTubeFormatsDto> GetFormatsAsync(
        string videoId,
        CancellationToken cancellationToken
    ) =>
        await GetJsonAsync<YouTubeFormatsDto>(
            $"api/YouTube/videos/{Uri.EscapeDataString(videoId)}/formats",
            cancellationToken
        );

    private async Task<T> GetJsonAsync<T>(string relativeUrl, CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync(
            relativeUrl,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken
        );

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        EnsureSuccess(response, body);

        return JsonSerializer.Deserialize<T>(body, JsonOptions)
            ?? throw new InvalidOperationException("MARS.YouTube returned an empty payload.");
    }

    private async Task<YouTubeDownloadedAudio> DownloadToFileAsync(
        string relativeUrl,
        string filePath,
        CancellationToken cancellationToken
    )
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var fileStarted = false;

        try
        {
            using var response = await httpClient.GetAsync(
                relativeUrl,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken
            );

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                EnsureSuccess(response, body);
            }

            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var destination = new FileStream(
                filePath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 64 * 1024,
                FileOptions.Asynchronous
            );

            fileStarted = true;
            await source.CopyToAsync(destination, cancellationToken);

            var formatId = response.Headers.TryGetValues("X-YouTube-Format-Id", out var values)
                ? values.FirstOrDefault()
                : null;

            return new YouTubeDownloadedAudio(ResolveContainer(response), formatId);
        }
        catch
        {
            // Недокачанный файл не должен выглядеть как готовый: резолверы
            // проверяют только существование пути.
            if (fileStarted)
            {
                TryDeleteFile(filePath);
            }

            throw;
        }
    }

    /// <summary>
    /// Контейнер фактически скачанного файла: расширение из заголовка ответа,
    /// затем Content-Type. Жёстко зашитый mp4 разошёлся бы с байтами, если
    /// сервис отдал mkv/webm.
    /// </summary>
    private static string? ResolveContainer(HttpResponseMessage response)
    {
        var fileName =
            response.Content.Headers.ContentDisposition?.FileNameStar
            ?? response.Content.Headers.ContentDisposition?.FileName;

        if (!string.IsNullOrWhiteSpace(fileName))
        {
            var extension = Path.GetExtension(fileName.Trim().Trim('"'))
                .TrimStart('.')
                .ToLowerInvariant();

            if (extension.Length > 0)
            {
                return extension;
            }
        }

        return response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() switch
        {
            "video/mp4" => "mp4",
            "video/webm" => "webm",
            "video/x-matroska" => "mkv",
            "audio/mp4" => "m4a",
            "audio/flac" => "flac",
            "audio/mpeg" => "mp3",
            "audio/ogg" => "opus",
            "audio/webm" => "webm",
            _ => null,
        };
    }

    private static string BuildFileUrl(
        string videoId,
        string kind,
        string? formatId,
        bool withAudio = false
    )
    {
        var url = $"api/YouTube/videos/{Uri.EscapeDataString(videoId)}/file?kind={kind}";

        if (!string.IsNullOrWhiteSpace(formatId))
        {
            url = string.Concat(url, "&formatId=", Uri.EscapeDataString(formatId));
        }

        if (withAudio)
        {
            url = string.Concat(url, "&withAudio=true");
        }

        return url;
    }

    private static void EnsureSuccess(HttpResponseMessage response, string body)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(BuildFailureMessage(response, body));
        }
    }

    private static string BuildFailureMessage(HttpResponseMessage response, string body)
    {
        var message =
            $"MARS.YouTube returned {(int)response.StatusCode} ({response.ReasonPhrase}).";
        var detail = TryReadDetail(body);

        return string.IsNullOrWhiteSpace(detail) ? message : string.Concat(message, " ", detail);
    }

    private static string? TryReadDetail(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);

            if (
                document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("detail", out var detail)
                && detail.ValueKind == JsonValueKind.String
            )
            {
                var value = detail.GetString()?.Trim();
                if (string.IsNullOrWhiteSpace(value))
                {
                    return null;
                }

                return value.Length > MaxDetailLength ? value[..MaxDetailLength] : value;
            }
        }
        catch (JsonException)
        {
            // Ответ не ProblemDetails — деталей нет, остаётся только код.
        }

        return null;
    }

    private static void TryDeleteFile(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch (IOException)
        {
            // Файл занят: уборка не должна подменять исходную ошибку.
        }
        catch (UnauthorizedAccessException)
        {
            // То же для прав доступа.
        }
    }

    private static YouTubeVideoInfo Map(YouTubeSearchItemDto item) =>
        new(
            item.VideoId,
            item.Url,
            item.Title,
            item.Author,
            TimeSpan.FromSeconds(item.DurationSeconds),
            item.ThumbnailUrl
        );

    private static YouTubeResolvedMedia Map(YtDlpMediaDto item) =>
        new(
            item.MediaId,
            item.Url,
            item.Title,
            item.Author,
            TimeSpan.FromSeconds(item.DurationSeconds),
            item.ThumbnailUrl,
            item.IsLive
        );

    private static YouTubeResolvedMedia Map(YtDlpPlaylistItemDto item) =>
        new(
            item.MediaId,
            item.Url,
            item.Title,
            item.Author,
            TimeSpan.FromSeconds(item.DurationSeconds),
            item.ThumbnailUrl,
            false
        );
}
