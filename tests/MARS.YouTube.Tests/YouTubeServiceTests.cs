using MARS.Shared.Contracts.YouTube.Rest;
using MARS.Shared.Kernel.Observability;
using MARS.YouTube.Application.Models;
using MARS.YouTube.Application.Ports;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Tests.Fakes;

namespace MARS.YouTube.Tests;

public class YouTubeServiceTests
{
    [Fact]
    public async Task SearchMapsYtDlpItemsToContract()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var runner = new StubRunner
        {
            SearchResult =
            [
                new YtDlpSearchItem(
                    "dQw4w9WgXcQ",
                    "Never Gonna Give You Up",
                    "Rick Astley",
                    212,
                    "https://img/cover.jpg"
                ),
            ],
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        var items = await service.SearchAsync("rick", 10, cancellationToken);

        var item = Assert.Single(items);
        Assert.Equal("dQw4w9WgXcQ", item.VideoId);
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", item.Url);
        Assert.Equal(10, runner.LastLimit);
    }

    [Fact]
    public async Task SearchCacheUsesNormalizedQueryAndLimit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var runner = new StubRunner
        {
            SearchResult = [new YtDlpSearchItem("dQw4w9WgXcQ", "Song", "Artist", 10, null)],
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger(),
            new YouTubeSearchCache(new ManualTimeProvider(DateTimeOffset.UtcNow))
        );

        await service.SearchAsync("  Rick   Astley ", 10, cancellationToken);
        await service.SearchAsync("rick astley", 10, cancellationToken);
        await service.SearchAsync("rick astley", 5, cancellationToken);
        await service.SearchAsync("other query", 10, cancellationToken);

        Assert.Equal(3, runner.SearchCallCount);
    }

    [Fact]
    public async Task SearchCacheExpiresAfterFiveMinutes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var runner = new StubRunner();
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger(),
            new YouTubeSearchCache(time)
        );

        await service.SearchAsync("rick", 10, cancellationToken);
        time.Advance(TimeSpan.FromMinutes(5) - TimeSpan.FromSeconds(1));
        await service.SearchAsync("rick", 10, cancellationToken);
        Assert.Equal(1, runner.SearchCallCount);

        time.Advance(TimeSpan.FromSeconds(2));
        await service.SearchAsync("rick", 10, cancellationToken);
        Assert.Equal(2, runner.SearchCallCount);
    }

    [Fact]
    public async Task SearchFailuresAreNotCached()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var runner = new StubRunner
        {
            SearchException = new InvalidOperationException("yt-dlp failed"),
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger(),
            new YouTubeSearchCache(new ManualTimeProvider(DateTimeOffset.UtcNow))
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SearchAsync("rick", 10, cancellationToken)
        );
        runner.SearchException = null;
        await service.SearchAsync("rick", 10, cancellationToken);

        Assert.Equal(2, runner.SearchCallCount);
    }

    [Fact]
    public async Task SearchCacheEvictsOldestEntryAtCapacity()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var runner = new StubRunner();
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger(),
            new YouTubeSearchCache(new ManualTimeProvider(DateTimeOffset.UtcNow))
        );

        for (var index = 0; index < 256; index++)
        {
            await service.SearchAsync($"query-{index}", 10, cancellationToken);
        }

        await service.SearchAsync("query-0", 10, cancellationToken);
        Assert.Equal(256, runner.SearchCallCount);

        await service.SearchAsync("query-256", 10, cancellationToken);
        await service.SearchAsync("query-0", 10, cancellationToken);
        await service.SearchAsync("query-255", 10, cancellationToken);

        Assert.Equal(258, runner.SearchCallCount);
    }

    [Fact]
    public async Task OnlyVideoDownloadRequestsFastRetry()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var runner = new StubRunner
        {
            DownloadResult = new YtDlpDownloadResult("/tmp/audio.m4a", "/tmp", "Title", "140"),
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        await service.DownloadAsync(
            "dQw4w9WgXcQ",
            YouTubeDownloadKind.Audio,
            1080,
            null,
            withAudio: false,
            cancellationToken
        );
        Assert.True(runner.LastDownloadRequest?.FastRetry);

        await service.DownloadMediaAsync(
            "https://soundcloud.com/forss/flickermood",
            YouTubeDownloadKind.Audio,
            1080,
            null,
            withAudio: false,
            cancellationToken
        );
        Assert.False(runner.LastDownloadRequest?.FastRetry);
    }

    [Fact]
    public async Task FormatsAreSplitIntoAudioAndVideo()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var runner = new StubRunner
        {
            VideoResult = new YtDlpVideoInfo(
                "dQw4w9WgXcQ",
                "Video",
                "Author",
                10,
                null,
                false,
                [
                    new YtDlpFormat("140", "m4a", 128, 0, 0, HasAudio: true, HasVideo: false),
                    new YtDlpFormat(
                        "137",
                        "mp4",
                        4000,
                        1920,
                        1080,
                        HasAudio: false,
                        HasVideo: true
                    ),
                ]
            ),
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        var formats = await service.GetFormatsAsync("dQw4w9WgXcQ", cancellationToken);

        Assert.Single(formats.Audio);
        Assert.Single(formats.Video);
        Assert.Equal("137", formats.Video[0].FormatId);
    }

    [Fact]
    public async Task PlaylistVideosRejectsNonYouTubeUrl()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var service = new YouTubeService(
            new StubRunner(),
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetPlaylistVideosAsync("https://example.com/list", 10, cancellationToken)
        );
    }

    [Fact]
    public void StatusFallsBackWhenBinaryIsMissing()
    {
        var service = new YouTubeService(
            new StubRunner(),
            new StubStatusSource
            {
                Snapshot = new YouTubeStatusSnapshot(null, "stable", null, null, true),
            },
            new RecordingActivityLogger()
        );

        var status = service.GetStatus();

        Assert.Equal("unavailable", status.YtDlpVersion);
        Assert.True(status.ProxyConfigured);
    }

    [Fact]
    public void StatusMapsDiagnosticsFlags()
    {
        var service = new YouTubeService(
            new StubRunner(),
            new StubStatusSource
            {
                Snapshot = new YouTubeStatusSnapshot(
                    "2026.01.01",
                    "stable",
                    null,
                    null,
                    true,
                    true
                ),
            },
            new RecordingActivityLogger()
        );

        var status = service.GetStatus();

        Assert.True(status.CookiesConfigured);
    }

    [Fact]
    public void StatusReportsBinaryVersion()
    {
        var service = new YouTubeService(
            new StubRunner(),
            new StubStatusSource
            {
                Snapshot = new YouTubeStatusSnapshot("2026.01.01", "stable", null, null, false),
            },
            new RecordingActivityLogger()
        );

        var status = service.GetStatus();

        Assert.Equal("2026.01.01", status.YtDlpVersion);
        Assert.False(status.ProxyConfigured);
    }

    [Fact]
    public async Task VideoMapsUrlAndLiveFlag()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var runner = new StubRunner
        {
            VideoResult = new YtDlpVideoInfo(
                "dQw4w9WgXcQ",
                "Live",
                "Author",
                0,
                "https://img",
                true,
                []
            ),
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        var video = await service.GetVideoAsync("dQw4w9WgXcQ", cancellationToken);

        Assert.True(video.IsLive);
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", video.Url);
    }

    [Fact]
    public async Task PlaylistSearchMapsPlaylistUrl()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var runner = new StubRunner
        {
            PlaylistsResult = [new YtDlpPlaylistItem("PL1", "List", "Owner")],
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        var playlists = await service.SearchPlaylistsAsync("lofi", 10, cancellationToken);

        var playlist = Assert.Single(playlists);
        Assert.Equal("https://www.youtube.com/playlist?list=PL1", playlist.Url);
        Assert.Equal("Owner", playlist.Author);
    }

    [Fact]
    public async Task PlaylistVideosMapWatchUrls()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var runner = new StubRunner
        {
            PlaylistVideosResult = [new YtDlpSearchItem("dQw4w9WgXcQ", "Song", "Artist", 42, null)],
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        var items = await service.GetPlaylistVideosAsync(
            "https://www.youtube.com/playlist?list=PL1",
            10,
            cancellationToken
        );

        var item = Assert.Single(items);
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", item.Url);
        Assert.Equal("https://www.youtube.com/playlist?list=PL1", runner.LastPlaylistUrl);
    }

    [Fact]
    public async Task EmptySearchQueryIsRejected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var service = new YouTubeService(
            new StubRunner(),
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.SearchAsync("   ", 10, cancellationToken)
        );
    }

    [Fact]
    public async Task ResolveMediaMapsYtDlpSoundCloudPayload()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var runner = new StubRunner
        {
            VideoResult = new YtDlpVideoInfo(
                "293",
                "Flickermood",
                "Forss",
                213,
                "https://i1.sndcdn.com/artworks.jpg",
                false,
                [],
                "https://soundcloud.com/forss/flickermood"
            ),
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        var media = await service.ResolveMediaAsync(
            "https://soundcloud.com/forss/flickermood",
            cancellationToken
        );

        Assert.Equal("293", media.MediaId);
        Assert.Equal("Flickermood", media.Title);
        Assert.Equal("https://soundcloud.com/forss/flickermood", media.Url);
        Assert.Equal("https://i1.sndcdn.com/artworks.jpg", media.ThumbnailUrl);
    }

    [Fact]
    public async Task ResolveMediaRejectsUnsupportedHost()
    {
        var service = new YouTubeService(
            new StubRunner(),
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ResolveMediaAsync(
                "https://example.com/track",
                TestContext.Current.CancellationToken
            )
        );

        Assert.Contains(
            "url must point to YouTube, SoundCloud or Yandex Music",
            exception.Message,
            StringComparison.Ordinal
        );
    }

    [Theory]
    [InlineData("https://music.yandex.ru/album/39688866/track/143540328")]
    [InlineData("https://music.yandex.com/album/39688866/track/143540328")]
    [InlineData("https://music.yandex.kz/album/39688866/track/143540328")]
    [InlineData("https://music.yandex.by/album/39688866/track/143540328")]
    [InlineData("https://music.yandex.ua/album/39688866/track/143540328")]
    public async Task ResolveMediaAcceptsYandexMusicHosts(string url)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var runner = new StubRunner
        {
            VideoResult = new YtDlpVideoInfo(
                "143540328",
                "VIBE COP",
                "HEALTH",
                173.01,
                "https://music-avatars.music.yandex.net/cover",
                false,
                [],
                url
            ),
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        var media = await service.ResolveMediaAsync(url, cancellationToken);

        Assert.Equal("143540328", media.MediaId);
        Assert.Equal("HEALTH", media.Author);
        Assert.Equal(url, runner.LastMediaUrl);
    }

    [Theory]
    [InlineData("https://music.yandex.ru/playlists/abc", true)]
    [InlineData("https://music.yandex.ru/album/1/track/2", true)]
    [InlineData("https://music.yandex.com/users/login/playlists/42", true)]
    [InlineData("https://music.yandex.net/playlists/abc", false)]
    [InlineData("https://sub.music.yandex.ru/playlists/abc", false)]
    [InlineData("http://music.yandex.ru/playlists/abc", true)]
    [InlineData("ftp://music.yandex.ru/playlists/abc", false)]
    [InlineData("not a url", false)]
    public void RecognizesYandexMusicUrls(string url, bool expected)
    {
        Assert.Equal(expected, YouTubeUrls.IsYandexMusicUrl(url));
    }

    [Fact]
    public async Task ResolveMediaPlaylistAcceptsYandexMusicUrl()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var url = "https://music.yandex.ru/users/login/playlists/abc";
        var runner = new StubRunner
        {
            PlaylistVideosResult =
            [
                new YtDlpSearchItem(
                    "143540328",
                    "VIBE COP",
                    "HEALTH",
                    173.01,
                    "https://music-avatars.music.yandex.net/cover",
                    url
                ),
            ],
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        var items = await service.ResolveMediaPlaylistAsync(url, 10, cancellationToken);

        var item = Assert.Single(items);
        Assert.Equal("143540328", item.MediaId);
        Assert.Equal("HEALTH", item.Author);
        Assert.Equal(url, runner.LastMediaPlaylistUrl);
        Assert.Equal(10, runner.LastMediaPlaylistLimit);
    }

    [Fact]
    public async Task DownloadMediaAcceptsYandexMusicUrl()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var url = "https://music.yandex.com/album/39688866/track/143540328";
        var runner = new StubRunner
        {
            DownloadResult = new YtDlpDownloadResult(
                "/tmp/track.mp3",
                "/tmp",
                "VIBE COP",
                "mp3-320k"
            ),
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        var media = await service.DownloadMediaAsync(
            url,
            YouTubeDownloadKind.Audio,
            1080,
            null,
            false,
            cancellationToken
        );

        Assert.Equal("audio/mpeg", media.ContentType);
        Assert.Equal(url, runner.LastDownloadRequest?.SourceUrl);
        Assert.Equal(url, media.VideoId);
    }

    [Fact]
    public async Task ResolveMediaPlaylistMapsItemsAndClampsLimit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var runner = new StubRunner
        {
            PlaylistVideosResult =
            [
                new YtDlpSearchItem(
                    "293",
                    "Flickermood",
                    "Forss",
                    213,
                    "https://i1.sndcdn.com/artworks.jpg",
                    "https://soundcloud.com/forss/flickermood"
                ),
            ],
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        var items = await service.ResolveMediaPlaylistAsync(
            "https://soundcloud.com/forss/sets/list",
            900,
            cancellationToken
        );

        var item = Assert.Single(items);
        Assert.Equal("293", item.MediaId);
        Assert.Equal("Flickermood", item.Title);
        Assert.Equal("Forss", item.Author);
        Assert.Equal(213, item.DurationSeconds);
        Assert.Equal("https://i1.sndcdn.com/artworks.jpg", item.ThumbnailUrl);
        Assert.Equal("https://soundcloud.com/forss/flickermood", item.Url);
        Assert.Equal("https://soundcloud.com/forss/sets/list", runner.LastMediaPlaylistUrl);
        Assert.Equal(500, runner.LastMediaPlaylistLimit);
    }

    [Fact]
    public async Task ResolveMediaPlaylistRejectsUnsupportedHost()
    {
        var service = new YouTubeService(
            new StubRunner(),
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ResolveMediaPlaylistAsync(
                "https://example.com/list",
                10,
                TestContext.Current.CancellationToken
            )
        );
    }

    [Fact]
    public async Task DownloadMediaPassesSourceUrlToYtDlp()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var runner = new StubRunner
        {
            DownloadResult = new YtDlpDownloadResult(
                "/tmp/audio.m4a",
                "/tmp",
                "Flickermood",
                "hls_aac_160k"
            ),
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        var media = await service.DownloadMediaAsync(
            "https://soundcloud.com/forss/flickermood",
            YouTubeDownloadKind.Audio,
            1080,
            null,
            false,
            cancellationToken
        );

        Assert.Equal("audio/mp4", media.ContentType);
        Assert.Equal(
            "https://soundcloud.com/forss/flickermood",
            runner.LastDownloadRequest?.SourceUrl
        );
        Assert.Equal("https://soundcloud.com/forss/flickermood", media.VideoId);
    }

    [Fact]
    public void PlaylistSearchUrlMatchesYoutubeFilter()
    {
        var url = YouTubeUrls.PlaylistSearch("lofi hip hop");

        Assert.Contains("search_query=lofi%20hip%20hop", url);
        Assert.Contains("sp=EgIQAw%253D%253D", url);
    }

    [Theory]
    [InlineData("/tmp/video.mp4", YouTubeDownloadKind.Video, "video/mp4")]
    [InlineData("/tmp/audio.m4a", YouTubeDownloadKind.Audio, "audio/mp4")]
    [InlineData("/tmp/audio.flac", YouTubeDownloadKind.Audio, "audio/flac")]
    [InlineData("/tmp/audio.webm", YouTubeDownloadKind.Audio, "audio/webm")]
    public async Task DownloadResolvesContentType(
        string path,
        YouTubeDownloadKind kind,
        string expected
    )
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var runner = new StubRunner
        {
            DownloadResult = new YtDlpDownloadResult(path, "/tmp", "Title", "140"),
        };
        var service = new YouTubeService(
            runner,
            new StubStatusSource(),
            new RecordingActivityLogger()
        );

        var media = await service.DownloadAsync(
            "dQw4w9WgXcQ",
            kind,
            1080,
            null,
            withAudio: false,
            cancellationToken
        );

        Assert.Equal(expected, media.ContentType);
        Assert.Equal("Title", media.Title);
    }

    [Fact]
    public async Task DownloadLogsSuccessAndFailure()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var activity = new RecordingActivityLogger();
        var runner = new StubRunner
        {
            DownloadResult = new YtDlpDownloadResult("/tmp/video.mp4", "/tmp", "Title", "137"),
        };
        var service = new YouTubeService(runner, new StubStatusSource(), activity);

        await service.DownloadAsync(
            "dQw4w9WgXcQ",
            YouTubeDownloadKind.Video,
            1080,
            null,
            withAudio: false,
            cancellationToken
        );

        var success = Assert.Single(activity.Activities);
        Assert.Equal("youtube", success.Category);
        Assert.Equal("media-downloaded", success.Action);
        Assert.Equal(BusinessActivityOutcome.Succeeded, success.Outcome);
        Assert.Equal("dQw4w9WgXcQ", success.SubjectId);
        Assert.DoesNotContain("/tmp", success.Summary);

        var failingRunner = new StubRunner
        {
            DownloadException = new InvalidOperationException("yt-dlp failed"),
        };
        var failingService = new YouTubeService(failingRunner, new StubStatusSource(), activity);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            failingService.DownloadAsync(
                "dQw4w9WgXcQ",
                YouTubeDownloadKind.Video,
                1080,
                null,
                withAudio: false,
                cancellationToken
            )
        );

        Assert.Equal(2, activity.Activities.Count);
        Assert.Equal(BusinessActivityOutcome.Failed, activity.Activities[^1].Outcome);
        Assert.IsType<InvalidOperationException>(Assert.Single(activity.Exceptions));
    }

    private sealed class RecordingActivityLogger : IBusinessActivityLogger
    {
        public List<BusinessActivity> Activities { get; } = [];

        public List<Exception> Exceptions { get; } = [];

        public void Log(BusinessActivity activity) => Activities.Add(activity);

        public void Log(BusinessActivity activity, Exception exception)
        {
            Activities.Add(activity);
            Exceptions.Add(exception);
        }
    }

    private sealed class StubRunner : IYtDlpRunner
    {
        public IReadOnlyList<YtDlpSearchItem> SearchResult { get; set; } = [];

        public Exception? SearchException { get; set; }

        public int SearchCallCount { get; private set; }

        public YtDlpVideoInfo VideoResult { get; set; } =
            new("dQw4w9WgXcQ", "Video", "Author", 0, null, false, []);

        public YtDlpDownloadResult DownloadResult { get; set; } =
            new("/tmp/video.mp4", "/tmp", "Title", "137");

        public Exception? DownloadException { get; set; }

        public IReadOnlyList<YtDlpPlaylistItem> PlaylistsResult { get; set; } = [];

        public IReadOnlyList<YtDlpSearchItem> PlaylistVideosResult { get; set; } = [];

        public string LastPlaylistSearchUrl { get; private set; } = string.Empty;

        public string LastPlaylistUrl { get; private set; } = string.Empty;

        public string LastMediaPlaylistUrl { get; private set; } = string.Empty;

        public int LastMediaPlaylistLimit { get; private set; }

        public string LastMediaUrl { get; private set; } = string.Empty;

        public YtDlpDownloadRequest? LastDownloadRequest { get; private set; }

        public int LastLimit { get; private set; }

        public Task<YtDlpVideoInfo> FetchVideoAsync(
            string videoId,
            CancellationToken cancellationToken
        ) => Task.FromResult(VideoResult);

        public Task<IReadOnlyList<YtDlpSearchItem>> SearchAsync(
            string query,
            int limit,
            CancellationToken cancellationToken
        )
        {
            SearchCallCount++;
            LastLimit = limit;
            var exception = SearchException;

            return exception is null
                ? Task.FromResult(SearchResult)
                : Task.FromException<IReadOnlyList<YtDlpSearchItem>>(exception);
        }

        public Task<IReadOnlyList<YtDlpPlaylistItem>> SearchPlaylistsAsync(
            string query,
            int limit,
            CancellationToken cancellationToken
        )
        {
            // Сервис передаёт в раннер сам поисковый запрос; URL строит раннер,
            // поэтому здесь фиксируем то, что видит runner-контракт.
            LastPlaylistSearchUrl = YouTubeUrls.PlaylistSearch(query);

            return Task.FromResult(PlaylistsResult);
        }

        public Task<IReadOnlyList<YtDlpSearchItem>> GetPlaylistVideosAsync(
            string playlistUrl,
            int limit,
            CancellationToken cancellationToken
        )
        {
            LastPlaylistUrl = playlistUrl;

            return Task.FromResult(PlaylistVideosResult);
        }

        public Task<YtDlpVideoInfo> FetchMediaAsync(string url, CancellationToken cancellationToken)
        {
            LastMediaUrl = url;

            return Task.FromResult(VideoResult);
        }

        public Task<IReadOnlyList<YtDlpSearchItem>> FetchMediaPlaylistAsync(
            string url,
            int limit,
            CancellationToken cancellationToken
        )
        {
            LastMediaPlaylistUrl = url;
            LastMediaPlaylistLimit = limit;

            return Task.FromResult(PlaylistVideosResult);
        }

        public Task<YtDlpDownloadResult> DownloadAsync(
            YtDlpDownloadRequest request,
            CancellationToken cancellationToken
        )
        {
            LastDownloadRequest = request;
            var exception = DownloadException;
            return exception is null
                ? Task.FromResult(DownloadResult)
                : Task.FromException<YtDlpDownloadResult>(exception);
        }
    }

    private sealed class StubStatusSource : IYouTubeStatusSource
    {
        public YouTubeStatusSnapshot Snapshot { get; set; } =
            new("2026.01.01", "stable", null, null, false);

        public YouTubeStatusSnapshot GetStatus() => Snapshot;
    }
}
