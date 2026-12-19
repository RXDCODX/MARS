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
    public void ParsesYandexMusicTrackWithArtist()
    {
        const string json = """
            {
              "id": "143540328",
              "title": "VIBE COP",
              "artist": "HEALTH",
              "duration": 173.01,
              "thumbnail": "https://music-avatars.music.yandex.net/cover/1000x1000",
              "webpage_url": "https://music.yandex.ru/album/39688866/track/143540328",
              "formats": [
                { "format_id": "mp3-320k", "ext": "mp3", "vcodec": "none", "abr": 320 }
              ]
            }
            """;

        var video = YtDlpJsonParser.ParseVideo(json);

        Assert.Equal("143540328", video.VideoId);
        Assert.Equal("VIBE COP", video.Title);
        Assert.Equal("HEALTH", video.Author);
        Assert.Equal(173.01, video.DurationSeconds);
        Assert.Equal("https://music-avatars.music.yandex.net/cover/1000x1000", video.ThumbnailUrl);
        Assert.Equal("https://music.yandex.ru/album/39688866/track/143540328", video.Url);
        var format = Assert.Single(video.Formats);
        Assert.Equal("mp3-320k", format.FormatId);
        Assert.True(format.IsAudioOnly);
    }

    [Fact]
    public void ParsesYandexEntriesWithArtistAndTrackUrlIdFallback()
    {
        const string json = """
            {
              "_type": "playlist",
              "entries": [
                {
                  "id": "143540328",
                  "title": "VIBE COP",
                  "artist": "HEALTH",
                  "duration": 173.01,
                  "thumbnail": "https://music-avatars.music.yandex.net/cover",
                  "webpage_url": "https://music.yandex.ru/album/39688866/track/143540328",
                  "url": "https://music.yandex.ru/album/39688866/track/143540328"
                },
                {
                  "url": "https://music.yandex.ru/album/8705700/track/57751041",
                  "ie_key": "YandexMusicTrack"
                },
                { "url": "https://music.yandex.ru/track/not-a-number" },
                { "url": "https://music.yandex.ru/album/8705700" }
              ]
            }
            """;

        var items = YtDlpJsonParser.ParseEntries(json, 10);

        Assert.Equal(2, items.Count);
        Assert.Equal("143540328", items[0].VideoId);
        Assert.Equal("HEALTH", items[0].Author);
        Assert.Equal(173.01, items[0].DurationSeconds);
        Assert.Equal("https://music-avatars.music.yandex.net/cover", items[0].ThumbnailUrl);
        Assert.Equal("https://music.yandex.ru/album/39688866/track/143540328", items[0].Url);
        Assert.Equal("57751041", items[1].VideoId);
        Assert.Equal("57751041", items[1].Title);
        Assert.Equal(string.Empty, items[1].Author);
        Assert.Equal("https://music.yandex.ru/album/8705700/track/57751041", items[1].Url);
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
