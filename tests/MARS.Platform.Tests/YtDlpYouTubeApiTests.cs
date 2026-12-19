using System.Net;
using MARS.Platform.Infrastructure.YouTube;
using Microsoft.Extensions.Options;

namespace MARS.Platform.Tests;

public class YtDlpYouTubeApiTests
{
    private const string VideoId = "dQw4w9WgXcQ";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SearchVideosUsesQueryAndMapsItems()
    {
        var (api, handler) = Create(_ =>
            RecordingHttpMessageHandler.Json(
                """
                [
                  {
                    "videoId": "dQw4w9WgXcQ",
                    "title": "Never Gonna Give You Up",
                    "author": "Rick Astley",
                    "durationSeconds": 125.5,
                    "thumbnailUrl": "https://i.ytimg.com/vi/dQw4w9WgXcQ/hq.jpg",
                    "url": "https://www.youtube.com/watch?v=dQw4w9WgXcQ"
                  }
                ]
                """
            )
        );

        var result = await api.SearchVideosAsync("rick astley", 5, Token);

        Assert.Equal(
            "http://youtube:8080/api/YouTube/search?query=rick%20astley&limit=5",
            Assert.Single(handler.Requests)
        );
        var video = Assert.Single(result);
        Assert.Equal(VideoId, video.Id);
        Assert.Equal("Never Gonna Give You Up", video.Title);
        Assert.Equal("Rick Astley", video.Author);
        Assert.Equal(TimeSpan.FromSeconds(125.5), video.Duration);
        Assert.Equal("https://i.ytimg.com/vi/dQw4w9WgXcQ/hq.jpg", video.ThumbnailUrl);
    }

    [Fact]
    public async Task SearchVideosWithZeroLimitDoesNotCallService()
    {
        var (api, handler) = Create(_ => RecordingHttpMessageHandler.Json("[]"));

        var result = await api.SearchVideosAsync("query", 0, Token);

        Assert.Empty(result);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task SearchPlaylistsUsesConfiguredLimit()
    {
        var (api, handler) = Create(
            _ =>
                RecordingHttpMessageHandler.Json(
                    """
                    [
                      {
                        "playlistId": "PL1",
                        "title": "Playlist",
                        "author": "Author",
                        "url": "https://www.youtube.com/playlist?list=PL1"
                      }
                    ]
                    """
                ),
            searchLimit: 7
        );

        var result = await api.SearchPlaylistsAsync("mix", Token);

        Assert.Equal(
            "http://youtube:8080/api/YouTube/playlists/search?query=mix&limit=7",
            Assert.Single(handler.Requests)
        );
        var playlist = Assert.Single(result);
        Assert.Equal("PL1", playlist.Id);
        Assert.Equal("Playlist", playlist.Title);
        Assert.Equal("Author", playlist.Author);
    }

    [Fact]
    public async Task PlaylistVideosUsesUrlAndContractLimit()
    {
        var (api, handler) = Create(_ => RecordingHttpMessageHandler.Json("[]"));
        var url = "https://www.youtube.com/playlist?list=PL1&si=abc";

        var result = await api.GetPlaylistVideosAsync(url, Token);

        Assert.Empty(result);
        var request = Assert.Single(handler.Requests);
        Assert.Contains("limit=200", request, StringComparison.Ordinal);
        Assert.Contains("url=https%3A%2F%2Fwww.youtube.com%2Fplaylist", request);
    }

    [Fact]
    public async Task ResolvePlaylistMapsItemsAndSendsEncodedUrl()
    {
        var (api, handler) = Create(_ =>
            RecordingHttpMessageHandler.Json(
                """
                [
                  {
                    "mediaId": "293",
                    "title": "Flickermood",
                    "author": "Forss",
                    "durationSeconds": 213.5,
                    "thumbnailUrl": "https://i1.sndcdn.com/artworks.jpg",
                    "url": "https://soundcloud.com/forss/flickermood"
                  }
                ]
                """
            )
        );

        var result = await api.ResolvePlaylistAsync(
            "https://soundcloud.com/forss/sets/list",
            Token
        );

        Assert.Equal(
            "http://youtube:8080/api/YouTube/media/playlist?url=https%3A%2F%2Fsoundcloud.com%2Fforss%2Fsets%2Flist",
            Assert.Single(handler.Requests)
        );
        var item = Assert.Single(result);
        Assert.Equal("293", item.Id);
        Assert.Equal("https://soundcloud.com/forss/flickermood", item.Url);
        Assert.Equal("Flickermood", item.Title);
        Assert.Equal("Forss", item.Author);
        Assert.Equal(TimeSpan.FromSeconds(213.5), item.Duration);
        Assert.Equal("https://i1.sndcdn.com/artworks.jpg", item.ThumbnailUrl);
        Assert.False(item.IsLive);
    }

    [Fact]
    public async Task ResolvePlaylistReturnsEmptyForEmptyPayload()
    {
        var (api, handler) = Create(_ => RecordingHttpMessageHandler.Json("[]"));

        var result = await api.ResolvePlaylistAsync(
            "https://soundcloud.com/forss/sets/list",
            Token
        );

        Assert.Empty(result);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task ResolvePlaylistFailureIncludesStatusCodeAndDetail()
    {
        var (api, _) = Create(_ =>
            RecordingHttpMessageHandler.Json(
                """{"title":"Invalid YouTube request","detail":"url must point to YouTube, SoundCloud or Yandex Music"}""",
                HttpStatusCode.BadRequest
            )
        );

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            api.ResolvePlaylistAsync("https://example.com/list", Token)
        );

        Assert.Contains("400", exception.Message, StringComparison.Ordinal);
        Assert.Contains(
            "url must point to YouTube, SoundCloud or Yandex Music",
            exception.Message,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task GetVideoMapsPayloadAndUsesExtractedId()
    {
        var (api, handler) = Create(_ =>
            RecordingHttpMessageHandler.Json(
                """
                {
                  "videoId": "dQw4w9WgXcQ",
                  "title": "Title",
                  "author": "Author",
                  "durationSeconds": 125,
                  "thumbnailUrl": null,
                  "url": "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
                  "isLive": false
                }
                """
            )
        );

        var video = await api.GetVideoAsync("https://youtu.be/dQw4w9WgXcQ?t=3", Token);

        Assert.NotNull(video);
        Assert.Equal(VideoId, video.Id);
        Assert.Equal(TimeSpan.FromSeconds(125), video.Duration);
        Assert.Null(video.ThumbnailUrl);
        Assert.Equal(
            $"http://youtube:8080/api/YouTube/videos/{VideoId}",
            Assert.Single(handler.Requests)
        );
    }

    [Fact]
    public async Task GetVideoReturnsNullOnNotFound()
    {
        var (api, _) = Create(_ => RecordingHttpMessageHandler.Json("", HttpStatusCode.NotFound));

        var video = await api.GetVideoAsync(VideoId, Token);

        Assert.Null(video);
    }

    [Fact]
    public async Task GetVideoReturnsNullWithoutHttpCallForUnknownLink()
    {
        var (api, handler) = Create(_ => RecordingHttpMessageHandler.Json("{}"));

        var video = await api.GetVideoAsync("https://example.com/not-youtube", Token);

        Assert.Null(video);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task FailureIncludesStatusCodeAndDetail()
    {
        var (api, _) = Create(_ =>
            RecordingHttpMessageHandler.Json(
                """{"title":"YouTube failure","detail":"yt-dlp exited with code 1"}""",
                HttpStatusCode.BadGateway
            )
        );

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            api.GetVideoAsync(VideoId, Token)
        );

        Assert.Contains("502", exception.Message, StringComparison.Ordinal);
        Assert.Contains("yt-dlp exited with code 1", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FormatsAreMappedToAudioAndVideoStreams()
    {
        var (api, _) = Create(_ =>
            RecordingHttpMessageHandler.Json(
                """
                {
                  "audio": [
                    {
                      "formatId": "140",
                      "container": "mp4",
                      "bitsPerSecond": 128000,
                      "width": 0,
                      "height": 0,
                      "isAudioOnly": true
                    }
                  ],
                  "video": [
                    {
                      "formatId": "137",
                      "container": "mp4",
                      "bitsPerSecond": 4000000,
                      "width": 1920,
                      "height": 1080,
                      "isAudioOnly": false
                    }
                  ]
                }
                """
            )
        );

        var audio = Assert.Single(await api.GetAudioStreamsAsync(VideoId, Token));
        var video = Assert.Single(await api.GetVideoStreamsAsync(VideoId, Token));

        Assert.Equal("140", audio.FormatId);
        Assert.Equal("mp4", audio.Container);
        Assert.Equal(128_000L, audio.BitsPerSecond);
        Assert.True(audio.IsAudioOnly);

        Assert.Equal("137", video.FormatId);
        Assert.Equal(1920, video.Width);
        Assert.Equal(1080, video.Height);
        Assert.Equal(4_000_000L, video.BitsPerSecond);
    }

    [Fact]
    public async Task DownloadAudioWritesFileAndPassesFormatId()
    {
        var (api, handler) = Create(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent([1, 2, 3]),
        });
        var directory = Path.Combine(Path.GetTempPath(), $"mars-yt-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "audio.m4a");

        try
        {
            await api.DownloadAsync(
                VideoId,
                new YouTubeAudioStream("140", "mp4", 128_000, true),
                path,
                Token
            );

            Assert.Equal(new byte[] { 1, 2, 3 }, await File.ReadAllBytesAsync(path, Token));
            var request = Assert.Single(handler.Requests);
            Assert.Contains("kind=audio", request, StringComparison.Ordinal);
            Assert.Contains("formatId=140", request, StringComparison.Ordinal);
            Assert.DoesNotContain("maxHeight", request, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    [Fact]
    public async Task DownloadAudioContainerFallsBackToFlacContentType()
    {
        var (api, _) = Create(_ =>
        {
            var content = new ByteArrayContent([13, 14]);
            content.Headers.ContentType = new("audio/flac");

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        var directory = Path.Combine(Path.GetTempPath(), $"mars-yt-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "audio");

        try
        {
            var audio = await api.DownloadAudioAsync(
                "https://music.yandex.ru/album/39688866/track/143540328",
                path,
                Token
            );

            Assert.Equal("flac", audio.Container);
            Assert.Equal(new byte[] { 13, 14 }, await File.ReadAllBytesAsync(path, Token));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    [Fact]
    public async Task DownloadVideoWithoutFormatIdLetsServiceChoose()
    {
        var (api, handler) = Create(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent([4, 5]),
        });
        var directory = Path.Combine(Path.GetTempPath(), $"mars-yt-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "video.mp4");

        try
        {
            await api.DownloadVideoAsync(
                VideoId,
                new YouTubeVideoStream(string.Empty, "mp4", 1920, 1080, 4_000_000),
                path,
                Token
            );

            Assert.Equal(new byte[] { 4, 5 }, await File.ReadAllBytesAsync(path, Token));
            var request = Assert.Single(handler.Requests);
            Assert.Contains("kind=video", request, StringComparison.Ordinal);
            Assert.DoesNotContain("formatId", request, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    [Fact]
    public async Task DownloadVideoOnlyStreamAsksServiceToMergeAudio()
    {
        var (api, handler) = Create(_ =>
        {
            var content = new ByteArrayContent([7, 8]);
            content.Headers.ContentType = new("video/mp4");
            content.Headers.ContentDisposition =
                new System.Net.Http.Headers.ContentDispositionHeaderValue("attachment")
                {
                    FileName = "\"Never Gonna Give You Up.mp4\"",
                };

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        var directory = Path.Combine(Path.GetTempPath(), $"mars-yt-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "video.mp4");

        try
        {
            var container = await api.DownloadVideoAsync(
                VideoId,
                new YouTubeVideoStream("137", "mp4", 1920, 1080, 4_000_000, HasAudio: false),
                path,
                Token
            );

            Assert.Equal("mp4", container);
            var request = Assert.Single(handler.Requests);
            Assert.Contains("formatId=137", request, StringComparison.Ordinal);
            Assert.Contains("withAudio=true", request, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    [Fact]
    public async Task DownloadVideoContainerFallsBackToResponseContentType()
    {
        var (api, _) = Create(_ =>
        {
            var content = new ByteArrayContent([11, 12]);
            content.Headers.ContentType = new("video/x-matroska");

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        var directory = Path.Combine(Path.GetTempPath(), $"mars-yt-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "video.mkv");

        try
        {
            var container = await api.DownloadVideoAsync(
                VideoId,
                new YouTubeVideoStream("137", "mp4", 1920, 1080, 4_000_000, HasAudio: false),
                path,
                Token
            );

            Assert.Equal("mkv", container);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    [Fact]
    public async Task DownloadMuxedStreamDoesNotDuplicateAudio()
    {
        var (api, handler) = Create(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent([9]),
        });
        var directory = Path.Combine(Path.GetTempPath(), $"mars-yt-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "video.mp4");

        try
        {
            await api.DownloadVideoAsync(
                VideoId,
                new YouTubeVideoStream("18", "mp4", 640, 360, 500_000, HasAudio: true),
                path,
                Token
            );

            var request = Assert.Single(handler.Requests);
            Assert.Contains("formatId=18", request, StringComparison.Ordinal);
            Assert.DoesNotContain("withAudio", request, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    [Fact]
    public async Task FormatsExposeAudioAndVideoFlags()
    {
        var (api, _) = Create(_ =>
            RecordingHttpMessageHandler.Json(
                """
                {
                  "audio": [],
                  "video": [
                    {
                      "formatId": "18",
                      "container": "mp4",
                      "bitsPerSecond": 500000,
                      "width": 640,
                      "height": 360,
                      "isAudioOnly": false,
                      "hasAudio": true,
                      "hasVideo": true
                    }
                  ]
                }
                """
            )
        );

        var stream = Assert.Single(await api.GetVideoStreamsAsync(VideoId, Token));

        Assert.Equal("18", stream.FormatId);
        Assert.True(stream.HasAudio);
    }

    [Fact]
    public async Task DownloadFailureDoesNotLeaveFile()
    {
        var (api, _) = Create(_ =>
            RecordingHttpMessageHandler.Json(
                """{"detail":"format is unavailable"}""",
                HttpStatusCode.BadGateway
            )
        );
        var directory = Path.Combine(Path.GetTempPath(), $"mars-yt-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "audio.m4a");

        try
        {
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                api.DownloadAsync(
                    VideoId,
                    new YouTubeAudioStream("140", "mp4", 128_000, true),
                    path,
                    Token
                )
            );

            Assert.Contains("format is unavailable", exception.Message, StringComparison.Ordinal);
            Assert.False(File.Exists(path));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    [Fact]
    public async Task FailedCopyRemovesPartiallyDownloadedFile()
    {
        var (api, _) = Create(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new ThrowingReadStream()),
        });
        var directory = Path.Combine(Path.GetTempPath(), $"mars-yt-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "audio.m4a");

        try
        {
            await Assert.ThrowsAsync<IOException>(() =>
                api.DownloadAsync(
                    VideoId,
                    new YouTubeAudioStream("140", "mp4", 128_000, true),
                    path,
                    Token
                )
            );

            Assert.False(File.Exists(path));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    private static (YtDlpYouTubeApi Api, RecordingHttpMessageHandler Handler) Create(
        Func<HttpRequestMessage, HttpResponseMessage> responder,
        int searchLimit = 10
    )
    {
        var handler = new RecordingHttpMessageHandler(responder);
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://youtube:8080/") };
        var api = new YtDlpYouTubeApi(
            client,
            Options.Create(new YouTubeClientOptions { SearchLimit = searchLimit })
        );

        return (api, handler);
    }

    /// <summary>
    /// Отдаёт один байт и обрывается: так проверяется уборка недокачанного
    /// файла на пути исключения.
    /// </summary>
    private sealed class ThrowingReadStream : Stream
    {
        private bool _served;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (!_served)
            {
                _served = true;
                buffer[offset] = 1;
                return 1;
            }

            throw new IOException("соединение оборвалось");
        }

        public override void Flush() { }

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
    }
}
