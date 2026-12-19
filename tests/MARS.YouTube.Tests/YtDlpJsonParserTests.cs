using MARS.YouTube.Infrastructure.YtDlp;

namespace MARS.YouTube.Tests;

public class YtDlpJsonParserTests
{
    [Fact]
    public void ParsesVideoAndSplitsFormats()
    {
        const string json = """
            {
              "id": "dQw4w9WgXcQ",
              "title": "Never Gonna Give You Up",
              "uploader": "Rick Astley",
              "duration": 212.5,
              "thumbnail": "https://i.ytimg.com/vi/dQw4w9WgXcQ/hqdefault.jpg",
              "webpage_url": "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
              "is_live": false,
              "formats": [
                { "format_id": "140", "ext": "m4a", "vcodec": "none", "acodec": "mp4a.40.2", "abr": 128, "width": null, "height": null },
                { "format_id": "137", "ext": "mp4", "vcodec": "avc1.640028", "acodec": "none", "tbr": 4000, "width": 1920, "height": 1080 },
                { "format_id": "251", "ext": "webm", "vcodec": "none", "acodec": "opus", "tbr": 160 },
                { "format_id": "18", "ext": "mp4", "vcodec": "avc1.42001E", "acodec": "mp4a.40.2", "tbr": 500, "width": 640, "height": 360 },
                { "format_id": "sb0", "ext": "mhtml", "vcodec": "none" }
              ]
            }
            """;

        var video = YtDlpJsonParser.ParseVideo(json);

        Assert.Equal("dQw4w9WgXcQ", video.VideoId);
        Assert.Equal("Never Gonna Give You Up", video.Title);
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", video.Url);
        Assert.Equal("Rick Astley", video.Author);
        Assert.Equal(212.5, video.DurationSeconds);
        Assert.Equal("https://i.ytimg.com/vi/dQw4w9WgXcQ/hqdefault.jpg", video.ThumbnailUrl);
        Assert.False(video.IsLive);
        Assert.Equal(4, video.Formats.Count);
        Assert.Contains(
            video.Formats,
            format =>
                format
                    is {
                        FormatId: "137",
                        Container: "mp4",
                        Height: 1080,
                        IsAudioOnly: false,
                        HasVideo: true,
                        HasAudio: false
                    }
        );
        Assert.Contains(
            video.Formats,
            format => format is { FormatId: "140", Container: "m4a", IsAudioOnly: true }
        );
        Assert.Contains(
            video.Formats,
            format =>
                format is { FormatId: "18", IsAudioOnly: false, HasVideo: true, HasAudio: true }
        );
    }

    [Fact]
    public void DetectsLiveVideoWithoutDuration()
    {
        const string json = """
            {
              "id": "live1234567",
              "title": "Live stream",
              "channel": "Channel",
              "duration": null,
              "live_status": "is_live",
              "formats": []
            }
            """;

        var video = YtDlpJsonParser.ParseVideo(json);

        Assert.True(video.IsLive);
        Assert.Equal(0, video.DurationSeconds);
        Assert.Equal("Channel", video.Author);
    }

    [Fact]
    public void ParsesSearchEntriesAndAppliesLimit()
    {
        const string json = """
            {
              "_type": "playlist",
              "entries": [
                { "id": "aaaaaaaaaaa", "title": "First", "channel": "One", "duration": 60, "thumbnails": [ { "url": "https://img/1.jpg" }, { "url": "https://img/2.jpg" } ] },
                { "id": "bbbbbbbbbbb", "title": "Second", "uploader": "Two", "duration": 90 },
                { "id": null, "title": "Broken" },
                { "id": "ccccccccccc", "title": "Third", "channel": "Three", "duration": 120 }
              ]
            }
            """;

        var items = YtDlpJsonParser.ParseEntries(json, 2);

        Assert.Equal(2, items.Count);
        Assert.Equal("aaaaaaaaaaa", items[0].VideoId);
        Assert.Equal("One", items[0].Author);
        Assert.Equal("https://img/2.jpg", items[0].ThumbnailUrl);
        Assert.Equal("bbbbbbbbbbb", items[1].VideoId);
        Assert.Equal("Two", items[1].Author);
    }

    [Fact]
    public void ParsesPlaylists()
    {
        const string json = """
            {
              "entries": [
                { "id": "PL123", "title": "Playlist one", "channel": "Owner" },
                { "playlist_id": "PL456", "title": "Playlist two", "uploader": "Other" },
                { "id": null, "title": "No id" }
              ]
            }
            """;

        var items = YtDlpJsonParser.ParsePlaylists(json, 10);

        Assert.Equal(2, items.Count);
        Assert.Equal(
            ("PL123", "Playlist one", "Owner"),
            (items[0].PlaylistId, items[0].Title, items[0].Author)
        );
        Assert.Equal("PL456", items[1].PlaylistId);
        Assert.Equal("Other", items[1].Author);
    }

    [Fact]
    public void RejectsEmptyResponse()
    {
        var exception = Assert.Throws<MARS.YouTube.Application.YtDlpException>(() =>
            YtDlpJsonParser.ParseVideo(" ")
        );

        Assert.Equal(MARS.YouTube.Application.YtDlpFailureKind.InvalidResponse, exception.Kind);
    }
}
