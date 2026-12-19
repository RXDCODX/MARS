using System.Globalization;
using System.Text.Json;
using MARS.YouTube.Application;
using MARS.YouTube.Application.Models;

namespace MARS.YouTube.Infrastructure.YtDlp;

/// <summary>
/// Разбирает JSON-ответы yt-dlp в прикладные модели.
/// </summary>
public static class YtDlpJsonParser
{
    public static YtDlpVideoInfo ParseVideo(string json)
    {
        using var document = Parse(json);
        var root = document.RootElement;

        var videoId = ReadString(root, "id");

        if (string.IsNullOrWhiteSpace(videoId))
        {
            throw YtDlpException.InvalidResponse("yt-dlp returned no video id.");
        }

        var formats = new List<YtDlpFormat>();

        if (
            root.TryGetProperty("formats", out var formatsElement)
            && formatsElement.ValueKind == JsonValueKind.Array
        )
        {
            formats.AddRange(ParseFormats(formatsElement));
        }

        return new YtDlpVideoInfo(
            videoId,
            ReadString(root, "title") ?? videoId,
            ReadString(root, "uploader")
                ?? ReadString(root, "channel")
                ?? ReadString(root, "artist")
                ?? string.Empty,
            ReadDouble(root, "duration"),
            ReadThumbnail(root),
            ReadBoolean(root, "is_live")
                || string.Equals(
                    ReadString(root, "live_status"),
                    "is_live",
                    StringComparison.Ordinal
                ),
            formats,
            ReadString(root, "webpage_url") ?? ReadString(root, "url")
        );
    }

    public static IReadOnlyList<YtDlpSearchItem> ParseEntries(string json, int limit)
    {
        using var document = Parse(json);
        var entries = ReadEntries(document.RootElement);

        return entries
            .Select(entry => new { Id = ReadEntryId(entry), Entry = entry })
            .Where(item => !string.IsNullOrWhiteSpace(item.Id))
            .Take(Math.Max(0, limit))
            .Select(item => new YtDlpSearchItem(
                item.Id!,
                ReadString(item.Entry, "title") ?? item.Id!,
                ReadString(item.Entry, "channel")
                    ?? ReadString(item.Entry, "uploader")
                    ?? ReadString(item.Entry, "artist")
                    ?? string.Empty,
                ReadDouble(item.Entry, "duration"),
                ReadThumbnail(item.Entry),
                ReadString(item.Entry, "webpage_url") ?? ReadString(item.Entry, "url")
            ))
            .ToList();
    }

    public static IReadOnlyList<YtDlpPlaylistItem> ParsePlaylists(string json, int limit)
    {
        using var document = Parse(json);
        var entries = ReadEntries(document.RootElement);

        return entries
            .Select(entry => new
            {
                Id = ReadString(entry, "id") ?? ReadString(entry, "playlist_id"),
                Entry = entry,
            })
            .Where(item => !string.IsNullOrWhiteSpace(item.Id))
            .Take(Math.Max(0, limit))
            .Select(item => new YtDlpPlaylistItem(
                item.Id!,
                ReadString(item.Entry, "title") ?? item.Id!,
                ReadString(item.Entry, "channel")
                    ?? ReadString(item.Entry, "uploader")
                    ?? ReadString(item.Entry, "playlist_channel")
            ))
            .ToList();
    }

    private static string? ReadEntryId(JsonElement entry)
    {
        var id = ReadString(entry, "id");

        if (!string.IsNullOrWhiteSpace(id))
        {
            return id;
        }

        return TryReadTrackId(ReadString(entry, "webpage_url") ?? ReadString(entry, "url"));
    }

    private static string? TryReadTrackId(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        const string marker = "/track/";
        var start = url.IndexOf(marker, StringComparison.OrdinalIgnoreCase);

        if (start < 0)
        {
            return null;
        }

        start += marker.Length;
        var end = start;

        while (end < url.Length && char.IsAsciiDigit(url[end]))
        {
            end++;
        }

        return end > start ? url[start..end] : null;
    }

    private static IEnumerable<YtDlpFormat> ParseFormats(JsonElement formats)
    {
        var result = new List<YtDlpFormat>();

        foreach (var format in formats.EnumerateArray())
        {
            var formatId = ReadString(format, "format_id");

            if (string.IsNullOrWhiteSpace(formatId))
            {
                continue;
            }

            var container = ReadString(format, "ext") ?? "unknown";

            if (container.Equals("mhtml", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var videoCodec = ReadString(format, "vcodec");
            var audioCodec = ReadString(format, "acodec");
            var hasVideo = !string.Equals(videoCodec, "none", StringComparison.OrdinalIgnoreCase);
            var hasAudio = !string.Equals(audioCodec, "none", StringComparison.OrdinalIgnoreCase);
            var width = (int)ReadDouble(format, "width");
            var height = (int)ReadDouble(format, "height");

            if (hasVideo && (width == 0 || height == 0))
            {
                continue;
            }

            if (!hasAudio && !hasVideo)
            {
                continue;
            }

            var bitsPerSecond = ReadDouble(format, "tbr");

            if (bitsPerSecond <= 0)
            {
                bitsPerSecond = ReadDouble(format, "vbr");
            }

            if (bitsPerSecond <= 0)
            {
                bitsPerSecond = ReadDouble(format, "abr");
            }

            result.Add(
                new YtDlpFormat(
                    formatId,
                    container,
                    bitsPerSecond,
                    width,
                    height,
                    hasAudio,
                    hasVideo
                )
            );
        }

        return result
            .OrderByDescending(format => format.IsAudioOnly ? 0 : format.Height)
            .ThenByDescending(format => format.BitsPerSecond)
            .ToList();
    }

    private static JsonDocument Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw YtDlpException.InvalidResponse("yt-dlp returned an empty response.");
        }

        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw YtDlpException.InvalidResponse("yt-dlp returned malformed JSON.", exception);
        }
    }

    private static IEnumerable<JsonElement> ReadEntries(JsonElement root)
    {
        if (
            root.TryGetProperty("entries", out var entries)
            && entries.ValueKind == JsonValueKind.Array
        )
        {
            return entries.EnumerateArray().ToList();
        }

        // Одиночное видео без списка: вызывающая сторона всё равно ждёт список.
        return root.ValueKind == JsonValueKind.Object && ReadString(root, "id") is not null
            ? [root]
            : [];
    }

    private static string? ReadString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return null;
        }

        return property.ValueKind switch
        {
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Number => property.GetRawText(),
            _ => null,
        };
    }

    private static double ReadDouble(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return 0;
        }

        return property.ValueKind switch
        {
            JsonValueKind.Number when property.TryGetDouble(out var value) => value,
            JsonValueKind.String
                when double.TryParse(
                    property.GetString(),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var parsed
                ) => parsed,
            _ => 0,
        };
    }

    private static bool ReadBoolean(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return false;
        }

        return (property.ValueKind == JsonValueKind.True)
            || (
                property.ValueKind == JsonValueKind.String
                && bool.TryParse(property.GetString(), out var parsed)
                && parsed
            );
    }

    private static string? ReadThumbnail(JsonElement element)
    {
        var thumbnail = ReadString(element, "thumbnail");

        if (!string.IsNullOrWhiteSpace(thumbnail))
        {
            return thumbnail;
        }

        if (
            element.TryGetProperty("thumbnails", out var thumbnails)
            && thumbnails.ValueKind == JsonValueKind.Array
        )
        {
            string? last = null;

            foreach (var item in thumbnails.EnumerateArray())
            {
                last = ReadString(item, "url") ?? last;
            }

            return last;
        }

        return null;
    }
}
