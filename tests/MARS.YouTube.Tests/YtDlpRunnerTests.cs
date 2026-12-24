using MARS.YouTube.Application;
using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Models;
using MARS.YouTube.Application.Services;
using MARS.YouTube.Infrastructure.YtDlp;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;
using MARS.YouTube.Infrastructure.YtDlp.Processes;
using MARS.YouTube.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.YouTube.Tests;

public class YtDlpRunnerTests
{
    [Fact]
    public async Task SuccessfulMetadataCallIsParsed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                0,
                """
                { "id": "dQw4w9WgXcQ", "title": "Video", "uploader": "Author", "duration": 10, "formats": [] }
                """,
                string.Empty,
                false
            ),
        };
        var runner = CreateRunner(executor, new YouTubeOptions());

        var video = await runner.FetchVideoAsync("dQw4w9WgXcQ", cancellationToken);

        Assert.Equal("dQw4w9WgXcQ", video.VideoId);
        Assert.Equal("Video", video.Title);
        Assert.Contains("--dump-single-json", executor.LastArguments);
    }

    [Fact]
    public async Task NonZeroExitBecomesSanitizedProcessFailure()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var options = new YouTubeOptions
        {
            CookiesFile = "/run/secrets/youtube-cookies.txt",
            ProxyUrl = "http://user:secret@proxy.internal:7890",
        };
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                1,
                string.Empty,
                "ERROR: failed with --cookies /run/secrets/youtube-cookies.txt via http://user:secret@proxy.internal:7890",
                false
            ),
        };
        var runner = CreateRunner(executor, options);

        var exception = await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.SearchAsync("cats", 5, cancellationToken)
        );

        Assert.Equal(YtDlpFailureKind.ProcessFailed, exception.Kind);
        Assert.Contains("ERROR", exception.Detail);
        Assert.DoesNotContain("/run/secrets/youtube-cookies.txt", exception.Detail);
        Assert.DoesNotContain("user:secret", exception.Detail);
    }

    [Fact]
    public async Task UnavailableVideoBecomesNotFound()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                1,
                string.Empty,
                "ERROR: [youtube] abc: Video unavailable",
                false
            ),
        };
        var runner = CreateRunner(executor, new YouTubeOptions());

        var exception = await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.FetchVideoAsync("abc", cancellationToken)
        );

        Assert.Equal(YtDlpFailureKind.NotFound, exception.Kind);
    }

    [Fact]
    public async Task TimeoutBecomesTimeoutFailure()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(-1, string.Empty, string.Empty, true),
        };
        var runner = CreateRunner(executor, new YouTubeOptions());

        var exception = await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.FetchVideoAsync("abc", cancellationToken)
        );

        Assert.Equal(YtDlpFailureKind.Timeout, exception.Kind);
    }

    [Fact]
    public async Task MalformedJsonBecomesInvalidResponse()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(0, "not json", string.Empty, false),
        };
        var runner = CreateRunner(executor, new YouTubeOptions());

        var exception = await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.FetchVideoAsync("abc", cancellationToken)
        );

        Assert.Equal(YtDlpFailureKind.InvalidResponse, exception.Kind);
    }

    [Fact]
    public async Task PlaylistSearchesUseFlatPlaylist()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        const string playlistsJson = """
            { "entries": [ { "id": "PL1", "title": "List", "channel": "Author" } ] }
            """;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(0, playlistsJson, string.Empty, false),
        };
        var runner = CreateRunner(executor, new YouTubeOptions());

        var playlists = await runner.SearchPlaylistsAsync("lofi", 5, cancellationToken);

        var playlist = Assert.Single(playlists);
        Assert.Equal("PL1", playlist.PlaylistId);
        Assert.Contains("--flat-playlist", executor.LastArguments);
        Assert.Contains(
            executor.LastArguments,
            argument => argument.Contains("search_query=lofi", StringComparison.Ordinal)
        );
    }

    [Fact]
    public async Task PlaylistVideosAreParsed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        const string videosJson = """
            { "entries": [ { "id": "dQw4w9WgXcQ", "title": "Song", "channel": "Artist", "duration": 42 } ] }
            """;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(0, videosJson, string.Empty, false),
        };
        var runner = CreateRunner(executor, new YouTubeOptions());

        var items = await runner.GetPlaylistVideosAsync(
            "https://www.youtube.com/playlist?list=PL1",
            10,
            cancellationToken
        );

        var item = Assert.Single(items);
        Assert.Equal("dQw4w9WgXcQ", item.VideoId);
        Assert.Equal(42, item.DurationSeconds);
        Assert.DoesNotContain("--no-playlist", executor.LastArguments);
    }

    [Fact]
    public async Task MediaMetadataCallParsesSoundCloudPayload()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        const string mediaJson = """
            {
              "id": "293",
              "title": "Flickermood",
              "uploader": "Forss",
              "duration": 213,
              "thumbnail": "https://i1.sndcdn.com/artworks.jpg",
              "webpage_url": "https://soundcloud.com/forss/flickermood",
              "is_live": false,
              "formats": []
            }
            """;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(0, mediaJson, string.Empty, false),
        };
        var runner = CreateRunner(executor, new YouTubeOptions());

        var media = await runner.FetchMediaAsync(
            "https://soundcloud.com/forss/flickermood",
            cancellationToken
        );

        Assert.Equal("293", media.VideoId);
        Assert.Equal("Flickermood", media.Title);
        Assert.Equal("Forss", media.Author);
        Assert.Equal(213, media.DurationSeconds);
        Assert.Equal("https://soundcloud.com/forss/flickermood", media.Url);
        Assert.Contains("--dump-single-json", executor.LastArguments);
        Assert.Contains("--no-playlist", executor.LastArguments);
        Assert.Contains("https://soundcloud.com/forss/flickermood", executor.LastArguments);
    }

    [Fact]
    public async Task MediaPlaylistCallParsesEntriesAndHonorsLimit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        const string playlistJson = """
            {
              "entries": [
                {
                  "id": "293",
                  "title": "Flickermood",
                  "uploader": "Forss",
                  "duration": 213,
                  "thumbnail": "https://i1.sndcdn.com/artworks.jpg",
                  "url": "https://soundcloud.com/forss/flickermood"
                },
                { "id": "294", "title": "Second", "uploader": "Forss", "duration": 10 }
              ]
            }
            """;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(0, playlistJson, string.Empty, false),
        };
        var runner = CreateRunner(executor, new YouTubeOptions());

        var items = await runner.FetchMediaPlaylistAsync(
            "https://soundcloud.com/forss/sets/list",
            1,
            cancellationToken
        );

        var item = Assert.Single(items);
        Assert.Equal("293", item.VideoId);
        Assert.Equal("Flickermood", item.Title);
        Assert.Equal("Forss", item.Author);
        Assert.Equal(213, item.DurationSeconds);
        Assert.Equal("https://soundcloud.com/forss/flickermood", item.Url);
        Assert.Contains("--flat-playlist", executor.LastArguments);
        Assert.Contains("https://soundcloud.com/forss/sets/list", executor.LastArguments);
    }

    [Fact]
    public async Task DownloadReturnsFileWithPrintedMetadata()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions { WorkDirectory = Path.Combine(directory.Root, "work") };
        var executor = new FakeYtDlpProcessExecutor();
        executor.OnExecute = arguments =>
        {
            var list = arguments.ToList();
            var outputTemplate = list[list.IndexOf("-o") + 1];
            var downloadDirectory = Path.GetDirectoryName(outputTemplate)!;

            File.WriteAllText(Path.Combine(downloadDirectory, "dQw4w9WgXcQ.mp4"), "media");
            File.WriteAllText(
                list[list.IndexOf("after_move:%(title)s") + 1],
                "Never Gonna Give You Up"
            );
            File.WriteAllText(list[list.IndexOf("after_move:%(format_id)s") + 1], "137+140");
        };
        var runner = CreateRunner(executor, options);

        var result = await runner.DownloadAsync(
            new YtDlpDownloadRequest("dQw4w9WgXcQ", YouTubeDownloadKind.Video, 1080, null),
            cancellationToken
        );

        Assert.True(File.Exists(result.FilePath));
        Assert.Equal("Never Gonna Give You Up", result.Title);
        Assert.Equal("137+140", result.FormatId);
        Assert.Equal(Path.GetDirectoryName(result.FilePath), result.DirectoryPath);
    }

    [Fact]
    public async Task FailedDownloadRemovesTemporaryDirectory()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions { WorkDirectory = Path.Combine(directory.Root, "work") };
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(1, string.Empty, "ERROR: failed", false),
        };
        var runner = CreateRunner(executor, options);

        await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.DownloadAsync(
                new YtDlpDownloadRequest("dQw4w9WgXcQ", YouTubeDownloadKind.Audio, 1080, null),
                cancellationToken
            )
        );

        Assert.False(
            Directory.Exists(options.WorkDirectory)
                && Directory.EnumerateDirectories(options.WorkDirectory).Any()
        );
    }

    [Fact]
    public async Task DownloadRetriesOnceAfter403()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions { WorkDirectory = Path.Combine(directory.Root, "work") };
        var executor = new FakeYtDlpProcessExecutor
        {
            OnExecute = arguments =>
            {
                var list = arguments.ToList();
                var downloadDirectory = Path.GetDirectoryName(list[list.IndexOf("-o") + 1])!;
                File.WriteAllText(Path.Combine(downloadDirectory, "dQw4w9WgXcQ.mp4"), "media");
                if (list.Contains("after_move:%(title)s"))
                {
                    File.WriteAllText(list[list.IndexOf("after_move:%(title)s") + 1], "Title");
                }
                if (list.Contains("after_move:%(format_id)s"))
                {
                    File.WriteAllText(list[list.IndexOf("after_move:%(format_id)s") + 1], "140");
                }
            },
            ResultByCall = (call, _) =>
                call == 1
                    ? new YtDlpProcessResult(
                        1,
                        string.Empty,
                        "ERROR: unable to download video data: HTTP Error 403: Forbidden",
                        false
                    )
                    : new YtDlpProcessResult(0, string.Empty, string.Empty, false),
        };
        var runner = CreateRunner(executor, options);

        var result = await runner.DownloadAsync(
            new YtDlpDownloadRequest("dQw4w9WgXcQ", YouTubeDownloadKind.Audio, 1080, null),
            cancellationToken
        );

        Assert.Equal(2, executor.Calls);
        Assert.Equal("Title", result.Title);
    }

    [Fact]
    public async Task MediaMetadataCallParsesYandexTrack()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        const string mediaJson = """
            {
              "id": "143540328",
              "title": "VIBE COP",
              "artist": "HEALTH",
              "duration": 173.01,
              "thumbnail": "https://music-avatars.music.yandex.net/cover/1000x1000",
              "webpage_url": "https://music.yandex.ru/album/39688866/track/143540328",
              "formats": []
            }
            """;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(0, mediaJson, string.Empty, false),
        };
        var runner = CreateRunner(executor, new YouTubeOptions());

        var media = await runner.FetchMediaAsync(
            "https://music.yandex.ru/album/39688866/track/143540328",
            cancellationToken
        );

        Assert.Equal("143540328", media.VideoId);
        Assert.Equal("VIBE COP", media.Title);
        Assert.Equal("HEALTH", media.Author);
        Assert.Equal(173.01, media.DurationSeconds);
        Assert.Equal("https://music-avatars.music.yandex.net/cover/1000x1000", media.ThumbnailUrl);
        Assert.Contains("--dump-single-json", executor.LastArguments);
        Assert.Contains("--no-playlist", executor.LastArguments);
        Assert.Contains(
            "https://music.yandex.ru/album/39688866/track/143540328",
            executor.LastArguments
        );
    }

    [Fact]
    public async Task YandexMediaPlaylistUsesNonFlatArgsAndClampsLimit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var entries = string.Join(
            ",",
            Enumerable
                .Range(1, 30)
                .Select(index =>
                    $"{{\"id\":\"{index}\",\"title\":\"Track {index}\",\"artist\":\"Artist {index}\",\"duration\":{index}}}"
                )
        );
        var playlistJson = "{\"entries\":[" + entries + "]}";
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(0, playlistJson, string.Empty, false),
        };
        var runner = CreateRunner(executor, new YouTubeOptions());

        var items = await runner.FetchMediaPlaylistAsync(
            "https://music.yandex.ru/playlists/abc",
            200,
            cancellationToken
        );

        Assert.Equal(25, items.Count);
        Assert.Equal("Artist 1", items[0].Author);
        var playlistEndIndex = executor.LastArguments.ToList().IndexOf("--playlist-end");
        Assert.True(playlistEndIndex >= 0);
        Assert.Equal("25", executor.LastArguments[playlistEndIndex + 1]);
        Assert.DoesNotContain("--flat-playlist", executor.LastArguments);
        Assert.DoesNotContain("--no-playlist", executor.LastArguments);
        Assert.Contains("https://music.yandex.ru/playlists/abc", executor.LastArguments);
    }

    [Fact]
    public async Task DownloadWithSmartPreviewWarningThrowsNotFound()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions { WorkDirectory = Path.Combine(directory.Root, "work") };
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                0,
                "{}",
                "WARNING: [yandexmusic:track] Track 143540328: server served a 'smart_preview' stream — the Yandex session may be stale.",
                false
            ),
            OnExecute = arguments =>
            {
                var list = arguments.ToList();
                var downloadDirectory = Path.GetDirectoryName(list[list.IndexOf("-o") + 1])!;

                File.WriteAllText(Path.Combine(downloadDirectory, "143540328.mp3"), "media");
                File.WriteAllText(list[list.IndexOf("after_move:%(title)s") + 1], "VIBE COP");
                File.WriteAllText(list[list.IndexOf("after_move:%(format_id)s") + 1], "mp3-192k");
            },
        };
        var runner = CreateRunner(executor, options);

        var exception = await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.DownloadAsync(
                new YtDlpDownloadRequest(
                    "https://music.yandex.ru/album/39688866/track/143540328",
                    YouTubeDownloadKind.Audio,
                    1080,
                    null,
                    SourceUrl: "https://music.yandex.ru/album/39688866/track/143540328"
                ),
                cancellationToken
            )
        );

        Assert.Equal(YtDlpFailureKind.NotFound, exception.Kind);
        Assert.Contains("preview", exception.Detail);
        Assert.False(
            Directory.Exists(options.WorkDirectory)
                && Directory.EnumerateDirectories(options.WorkDirectory).Any()
        );
    }

    [Fact]
    public async Task DownloadWithPreviewFormatIdThrowsNotFound()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions { WorkDirectory = Path.Combine(directory.Root, "work") };
        var executor = new FakeYtDlpProcessExecutor
        {
            OnExecute = arguments =>
            {
                var list = arguments.ToList();
                var downloadDirectory = Path.GetDirectoryName(list[list.IndexOf("-o") + 1])!;

                File.WriteAllText(Path.Combine(downloadDirectory, "track.mp4"), "media");
            },
        };
        var runner = CreateRunner(executor, options);

        var exception = await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.DownloadAsync(
                new YtDlpDownloadRequest("track", YouTubeDownloadKind.Audio, 1080, "audio-preview"),
                cancellationToken
            )
        );

        Assert.Equal(YtDlpFailureKind.NotFound, exception.Kind);
        Assert.Contains("preview", exception.Detail);
    }

    [Fact]
    public async Task YandexAlbumNotFoundBecomesNotFound()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                1,
                string.Empty,
                "ERROR: [yandexmusic:album] album 39688866 not found in page",
                false
            ),
        };
        var runner = CreateRunner(executor, new YouTubeOptions());

        var exception = await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.FetchMediaAsync("https://music.yandex.ru/album/39688866", cancellationToken)
        );

        Assert.Equal(YtDlpFailureKind.NotFound, exception.Kind);
    }

    [Fact]
    public void BinaryUnavailableFactoryKeepsKind()
    {
        var exception = YtDlpException.BinaryUnavailable("missing");

        Assert.Equal(YtDlpFailureKind.BinaryUnavailable, exception.Kind);
        Assert.Equal("missing", exception.Detail);
    }

    [Fact]
    public async Task ResolvesCookieSourceOnEveryInvocation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                0,
                """{ "id": "dQw4w9WgXcQ", "title": "Video", "formats": [] }""",
                string.Empty,
                false
            ),
        };
        var resolver = new StubCookieSourceResolver
        {
            Resolution = new CookieSourceResolution(
                CookieSourceKind.Environment,
                "/run/secrets/env-cookies.txt"
            ),
        };
        var runner = new YtDlpRunner(
            new FakeYtDlpBinaryManager(),
            executor,
            Options.Create(new YouTubeOptions()),
            NullLogger<YtDlpRunner>.Instance,
            resolver
        );

        await runner.FetchVideoAsync("dQw4w9WgXcQ", cancellationToken);
        Assert.Contains("/run/secrets/env-cookies.txt", executor.LastArguments);

        executor.LastArguments.Clear();
        resolver.Resolution = new CookieSourceResolution(
            CookieSourceKind.Managed,
            "/run/cookies/private/active-cookies.txt"
        );
        await runner.FetchVideoAsync("dQw4w9WgXcQ", cancellationToken);
        Assert.Contains("/run/cookies/private/active-cookies.txt", executor.LastArguments);

        executor.LastArguments.Clear();
        resolver.Resolution = new CookieSourceResolution(CookieSourceKind.None, null);
        await runner.FetchVideoAsync("dQw4w9WgXcQ", cancellationToken);
        Assert.DoesNotContain("--cookies", executor.LastArguments);
    }

    [Fact]
    public async Task CookieAuthFailureOnTrackFetchNotifiesNotifier()
    {
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                1,
                string.Empty,
                "ERROR: [youtube] dQw4w9WgXcQ: Sign in to confirm you're not a bot.",
                false
            ),
        };
        var notifier = new RecordingCookieNotifier();
        var runner = CreateRunner(executor, new YouTubeOptions(), notifier);

        var exception = await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.FetchMediaAsync(
                "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
                TestContext.Current.CancellationToken
            )
        );

        var failure = Assert.Single(notifier.TrackFailures);
        Assert.Equal(CookieProvider.YouTube, failure.Provider);
        Assert.Equal(exception.Detail, failure.Detail);
        Assert.Contains("not a bot", failure.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task YandexPreviewFailureOnDownloadNotifiesYandexMusic()
    {
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(1, string.Empty, "ERROR: smart_preview", false),
        };
        var notifier = new RecordingCookieNotifier();
        var runner = CreateRunner(executor, new YouTubeOptions(), notifier);

        await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.DownloadAsync(
                new YtDlpDownloadRequest(
                    "track",
                    YouTubeDownloadKind.Audio,
                    0,
                    null,
                    SourceUrl: "https://music.yandex.ru/album/1/track/2"
                ),
                TestContext.Current.CancellationToken
            )
        );

        var failure = Assert.Single(notifier.TrackFailures);
        Assert.Equal(CookieProvider.YandexMusic, failure.Provider);
        Assert.Contains("preview", failure.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task NonCookieAndSearchFailuresDoNotNotify()
    {
        var notifier = new RecordingCookieNotifier();
        var unavailable = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                1,
                string.Empty,
                "ERROR: [youtube] abc: Video unavailable",
                false
            ),
        };
        var runner = CreateRunner(unavailable, new YouTubeOptions(), notifier);

        await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.FetchMediaAsync(
                "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
                TestContext.Current.CancellationToken
            )
        );

        var botCheck = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                1,
                string.Empty,
                "ERROR: Sign in to confirm you're not a bot",
                false
            ),
        };
        runner = CreateRunner(botCheck, new YouTubeOptions(), notifier);

        await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.SearchAsync("cats", 5, TestContext.Current.CancellationToken)
        );

        Assert.Empty(notifier.TrackFailures);
    }

    [Fact]
    public async Task NotifierFailureDoesNotMaskYtDlpFailure()
    {
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                1,
                string.Empty,
                "ERROR: Sign in to confirm you're not a bot",
                false
            ),
        };
        var notifier = new RecordingCookieNotifier { Throw = true };
        var runner = CreateRunner(executor, new YouTubeOptions(), notifier);

        var exception = await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.FetchVideoAsync("dQw4w9WgXcQ", TestContext.Current.CancellationToken)
        );

        Assert.Equal(YtDlpFailureKind.ProcessFailed, exception.Kind);
        Assert.Single(notifier.TrackFailures);
    }

    [Fact]
    public async Task CookieFailureRecordsProbeTargetsForTrackEntryPoints()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions { WorkDirectory = Path.Combine(directory.Root, "work") };
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                1,
                string.Empty,
                "ERROR: Sign in to confirm you're not a bot",
                false
            ),
        };
        var recorder = new RecordingCookieProbeTargetRecorder();
        var runner = CreateRunner(executor, options, recorder: recorder);

        await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.FetchVideoAsync("abc12345678", cancellationToken)
        );
        await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.FetchMediaAsync("https://www.youtube.com/watch?v=dQw4w9WgXcQ", cancellationToken)
        );
        await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.DownloadAsync(
                new YtDlpDownloadRequest("abc12345678", YouTubeDownloadKind.Audio, 0, null),
                cancellationToken
            )
        );
        await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.DownloadAsync(
                new YtDlpDownloadRequest(
                    "track",
                    YouTubeDownloadKind.Audio,
                    0,
                    null,
                    SourceUrl: "https://music.yandex.ru/album/1/track/2"
                ),
                cancellationToken
            )
        );

        Assert.Equal(
            [
                (CookieProvider.YouTube, YouTubeUrls.Watch("abc12345678")),
                (CookieProvider.YouTube, "https://www.youtube.com/watch?v=dQw4w9WgXcQ"),
                (CookieProvider.YouTube, YouTubeUrls.Watch("abc12345678")),
                (CookieProvider.YandexMusic, "https://music.yandex.ru/album/1/track/2"),
            ],
            recorder.Records.ToArray()
        );
    }

    [Fact]
    public async Task NonCookieAndSearchFailuresDoNotRecordProbeTargets()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var recorder = new RecordingCookieProbeTargetRecorder();
        var unavailable = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                1,
                string.Empty,
                "ERROR: [youtube] abc: Video unavailable",
                false
            ),
        };
        var runner = CreateRunner(unavailable, new YouTubeOptions(), recorder: recorder);

        await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.FetchMediaAsync("https://www.youtube.com/watch?v=dQw4w9WgXcQ", cancellationToken)
        );

        var botCheck = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                1,
                string.Empty,
                "ERROR: Sign in to confirm you're not a bot",
                false
            ),
        };
        runner = CreateRunner(botCheck, new YouTubeOptions(), recorder: recorder);

        await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.SearchAsync("cats", 5, cancellationToken)
        );
        await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.SearchPlaylistsAsync("cats", 5, cancellationToken)
        );
        await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.GetPlaylistVideosAsync(
                "https://www.youtube.com/playlist?list=PL1",
                5,
                cancellationToken
            )
        );
        await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.FetchMediaPlaylistAsync(
                "https://www.youtube.com/playlist?list=PL1",
                5,
                cancellationToken
            )
        );

        Assert.Empty(recorder.Records);
    }

    [Fact]
    public async Task ProbeTargetRecorderFailureDoesNotMaskYtDlpFailure()
    {
        var executor = new FakeYtDlpProcessExecutor
        {
            Result = new YtDlpProcessResult(
                1,
                string.Empty,
                "ERROR: Sign in to confirm you're not a bot",
                false
            ),
        };
        var recorder = new RecordingCookieProbeTargetRecorder { Throw = true };
        var runner = CreateRunner(executor, new YouTubeOptions(), recorder: recorder);

        var exception = await Assert.ThrowsAsync<YtDlpException>(() =>
            runner.FetchVideoAsync("dQw4w9WgXcQ", TestContext.Current.CancellationToken)
        );

        Assert.Equal(YtDlpFailureKind.ProcessFailed, exception.Kind);
        Assert.Single(recorder.Records);
    }

    [Fact]
    public async Task SearchIsNotBlockedByHangingDownload()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions
        {
            WorkDirectory = Path.Combine(directory.Root, "work"),
            MaxConcurrentDownloads = 1,
            MetadataMaxConcurrency = 1,
        };
        var executor = new ConcurrencyTestExecutor { BlockDownloadsOnly = true };
        var runner = CreateRunner(executor, options);

        var download = runner.DownloadAsync(
            new YtDlpDownloadRequest("dQw4w9WgXcQ", YouTubeDownloadKind.Audio, 1080, null),
            cancellationToken
        );
        await executor.DownloadStartedOnce.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

        var items = await runner
            .SearchAsync("cats", 5, cancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

        Assert.Empty(items);
        Assert.Equal(1, executor.MetadataStartedCount);
        Assert.False(download.IsCompleted);

        executor.ReleaseAll();
        await Assert.ThrowsAsync<YtDlpException>(() => download);
    }

    [Fact]
    public async Task MetadataConcurrencyLimitIsIndependent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var options = new YouTubeOptions { MaxConcurrentDownloads = 5, MetadataMaxConcurrency = 2 };
        var executor = new ConcurrencyTestExecutor();
        var runner = CreateRunner(executor, options);

        var searches = Enumerable
            .Range(0, 3)
            .Select(index => runner.SearchAsync($"query-{index}", 5, cancellationToken))
            .ToArray();
        await executor.TwoStarted.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

        Assert.Equal(2, executor.StartedCount);
        Assert.Equal(2, executor.MaxActive);

        executor.ReleaseAll();
        await Task.WhenAll(searches);

        Assert.Equal(2, executor.MaxActive);
        Assert.Equal(3, executor.MetadataStartedCount);
    }

    [Fact]
    public async Task DownloadConcurrencyLimitIsIndependent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var options = new YouTubeOptions
        {
            WorkDirectory = Path.Combine(directory.Root, "work"),
            MaxConcurrentDownloads = 2,
            MetadataMaxConcurrency = 5,
        };
        var executor = new ConcurrencyTestExecutor();
        var runner = CreateRunner(executor, options);

        var downloads = Enumerable
            .Range(0, 3)
            .Select(_ =>
                runner.DownloadAsync(
                    new YtDlpDownloadRequest("dQw4w9WgXcQ", YouTubeDownloadKind.Audio, 1080, null),
                    cancellationToken
                )
            )
            .ToArray();
        await executor.TwoStarted.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);

        Assert.Equal(2, executor.StartedCount);
        Assert.Equal(2, executor.MaxActive);

        executor.ReleaseAll();
        foreach (var download in downloads)
        {
            await Assert.ThrowsAsync<YtDlpException>(() => download);
        }

        Assert.Equal(2, executor.MaxActive);
        Assert.Equal(3, executor.DownloadStartedCount);
    }

    private sealed class ConcurrencyTestExecutor : IYtDlpProcessExecutor
    {
        private readonly TaskCompletionSource _startedTwo = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private readonly TaskCompletionSource _downloadStarted = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private readonly TaskCompletionSource _releaseAll = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private int _started;
        private int _downloadStartedCount;
        private int _metadataStartedCount;
        private int _active;
        private int _maxActive;

        public bool BlockDownloadsOnly { get; init; }

        public int StartedCount => Volatile.Read(ref _started);

        public int DownloadStartedCount => Volatile.Read(ref _downloadStartedCount);

        public int MetadataStartedCount => Volatile.Read(ref _metadataStartedCount);

        public int MaxActive => Volatile.Read(ref _maxActive);

        public Task DownloadStartedOnce => _downloadStarted.Task;

        public Task TwoStarted => _startedTwo.Task;

        public void ReleaseAll() => _releaseAll.TrySetResult();

        public async Task<YtDlpProcessResult> ExecuteAsync(
            string fileName,
            IReadOnlyList<string> arguments,
            TimeSpan timeout,
            CancellationToken cancellationToken
        )
        {
            var isDownload = arguments.Contains("-o");
            var active = Interlocked.Increment(ref _active);
            UpdateMaxActive(active);
            var started = Interlocked.Increment(ref _started);

            if (isDownload)
            {
                Interlocked.Increment(ref _downloadStartedCount);
                _downloadStarted.TrySetResult();
            }
            else
            {
                Interlocked.Increment(ref _metadataStartedCount);
            }

            if (started >= 2)
            {
                _startedTwo.TrySetResult();
            }

            try
            {
                if (!BlockDownloadsOnly || isDownload)
                {
                    await _releaseAll.Task.WaitAsync(cancellationToken);
                }
            }
            finally
            {
                Interlocked.Decrement(ref _active);
            }

            return isDownload
                ? new YtDlpProcessResult(1, string.Empty, "ERROR: failed", false)
                : new YtDlpProcessResult(0, """{"entries":[]}""", string.Empty, false);
        }

        private void UpdateMaxActive(int active)
        {
            int current;
            do
            {
                current = Volatile.Read(ref _maxActive);
                if (active <= current)
                {
                    return;
                }
            } while (Interlocked.CompareExchange(ref _maxActive, active, current) != current);
        }
    }

    private sealed class StubCookieSourceResolver
        : MARS.YouTube.Application.Ports.ICookieSourceResolver
    {
        public CookieSourceResolution Resolution { get; set; } = new(CookieSourceKind.None, null);

        public CookieSourceResolution Resolve() => Resolution;
    }

    private static YtDlpRunner CreateRunner(
        IYtDlpProcessExecutor executor,
        YouTubeOptions options,
        RecordingCookieNotifier? notifier = null,
        RecordingCookieProbeTargetRecorder? recorder = null
    ) =>
        new(
            new FakeYtDlpBinaryManager(),
            executor,
            Options.Create(options),
            NullLogger<YtDlpRunner>.Instance,
            cookieNotifier: notifier,
            probeTargetRecorder: recorder
        );
}
