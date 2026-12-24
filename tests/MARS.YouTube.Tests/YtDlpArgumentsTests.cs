using MARS.Shared.Constants.YouTube;
using MARS.YouTube.Application.Models;
using MARS.YouTube.Infrastructure.YtDlp;
using MARS.YouTube.Infrastructure.YtDlp.Configuration;

namespace MARS.YouTube.Tests;

public class YtDlpArgumentsTests
{
    private static YouTubeOptions Options() =>
        new()
        {
            BinaryDirectory = "/app/yt-dlp",
            WorkDirectory = "/tmp/mars-ytdlp",
            ProxyUrl = "http://egress-proxy:7890",
            CookiesFile = "/run/secrets/youtube-cookies.txt",
            MaxConcurrentDownloads = 2,
        };

    [Fact]
    public void CommonArgumentsAreAlwaysPresent()
    {
        var arguments = YtDlpArguments.BuildMetadata(
            "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
            Options()
        );

        Assert.Contains("--ignore-config", arguments);
        Assert.Contains("--no-warnings", arguments);
        Assert.Contains("--no-progress", arguments);
        Assert.Contains("--newline", arguments);
        Assert.Contains("--proxy", arguments);
        Assert.Contains("http://egress-proxy:7890", arguments);
        Assert.Contains("--cookies", arguments);
        Assert.Contains("/run/secrets/youtube-cookies.txt", arguments);
        Assert.Contains("--plugin-dirs", arguments);
        Assert.Contains(Path.Combine("/app/yt-dlp", "yt-dlp-plugins"), arguments);
    }

    [Fact]
    public void MetadataForcesSingleVideoJson()
    {
        var arguments = YtDlpArguments.BuildMetadata(
            "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
            Options()
        );

        Assert.Contains("--dump-single-json", arguments);
        Assert.Contains("--no-playlist", arguments);
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", arguments[^1]);
    }

    [Fact]
    public void SearchUsesYtSearchAndFlatPlaylist()
    {
        var arguments = YtDlpArguments.BuildSearch("lofi hip hop", 7, Options());

        Assert.Contains("--dump-single-json", arguments);
        Assert.Contains("--flat-playlist", arguments);
        Assert.Contains("--no-playlist", arguments);
        Assert.Contains("ytsearch7:lofi hip hop", arguments);
    }

    [Fact]
    public void PlaylistSearchKeepsPlaylistEnabled()
    {
        var arguments = YtDlpArguments.BuildPlaylistSearch(
            "https://www.youtube.com/results?search_query=lofi&sp=EgIQAw%253D%253D",
            5,
            Options()
        );

        Assert.Contains("--flat-playlist", arguments);
        Assert.DoesNotContain("--no-playlist", arguments);
        Assert.Contains("--playlist-end", arguments);
        Assert.Contains("5", arguments);
    }

    [Fact]
    public void PlaylistVideosKeepPlaylistEnabled()
    {
        var arguments = YtDlpArguments.BuildPlaylistVideos(
            "https://www.youtube.com/playlist?list=PL1",
            Options()
        );

        Assert.Contains("--flat-playlist", arguments);
        Assert.Contains("--dump-single-json", arguments);
        Assert.DoesNotContain("--no-playlist", arguments);
        Assert.Equal("https://www.youtube.com/playlist?list=PL1", arguments[^1]);
    }

    [Fact]
    public void YandexMusicPlaylistIsExtractedNonFlatWithClampedLimit()
    {
        var arguments = YtDlpArguments.BuildMediaPlaylistVideos(
            "https://music.yandex.ru/playlists/abc",
            200,
            Options()
        );

        Assert.Contains("--dump-single-json", arguments);
        Assert.DoesNotContain("--flat-playlist", arguments);
        Assert.Equal("25", arguments[arguments.ToList().IndexOf("--playlist-end") + 1]);
        Assert.Equal("https://music.yandex.ru/playlists/abc", arguments[^1]);
    }

    [Fact]
    public void YandexMusicPlaylistHonorsSmallerLimit()
    {
        var arguments = YtDlpArguments.BuildMediaPlaylistVideos(
            "https://music.yandex.com/users/login/playlists/42",
            10,
            Options()
        );

        Assert.Equal("10", arguments[arguments.ToList().IndexOf("--playlist-end") + 1]);
    }

    [Fact]
    public void MediaPlaylistForNonYandexHostsStaysFlat()
    {
        var arguments = YtDlpArguments.BuildMediaPlaylistVideos(
            "https://soundcloud.com/forss/sets/list",
            10,
            Options()
        );

        Assert.Contains("--flat-playlist", arguments);
        Assert.DoesNotContain("--playlist-end", arguments);
        Assert.Equal("https://soundcloud.com/forss/sets/list", arguments[^1]);
    }

    [Fact]
    public void DownloadAudioUsesM4aSelector()
    {
        var request = new YtDlpDownloadRequest(
            "dQw4w9WgXcQ",
            YouTubeDownloadKind.Audio,
            1080,
            null
        );

        var arguments = YtDlpArguments.BuildDownload(
            request,
            Options(),
            "/tmp/video/%(id)s.%(ext)s",
            "/tmp/video/title.txt",
            "/tmp/video/format.txt"
        );

        Assert.Contains("--no-playlist", arguments);
        Assert.Contains("--no-warnings", arguments);
        Assert.Contains("--merge-output-format", arguments);
        Assert.Contains("mp4", arguments);
        Assert.Contains(YtDlpArgumentsConstants.AudioSelector, arguments);
        Assert.DoesNotContain("--recode-video", arguments);
        Assert.DoesNotContain("--socket-timeout", arguments);
        Assert.DoesNotContain("--retries", arguments);
        Assert.Contains("after_move:%(title)s", arguments);
        Assert.Contains("after_move:%(format_id)s", arguments);
    }

    [Fact]
    public void FastRetryDownloadLimitsSocketTimeoutAndRetries()
    {
        var request = new YtDlpDownloadRequest(
            "dQw4w9WgXcQ",
            YouTubeDownloadKind.Audio,
            1080,
            null,
            FastRetry: true
        );

        var arguments = YtDlpArguments.BuildDownload(
            request,
            Options(),
            "/tmp/video/%(id)s.%(ext)s",
            "/tmp/video/title.txt",
            "/tmp/video/format.txt"
        );

        var argumentList = arguments.ToList();
        Assert.Equal("15", argumentList[argumentList.IndexOf("--socket-timeout") + 1]);
        Assert.Equal("1", argumentList[argumentList.IndexOf("--retries") + 1]);
    }

    [Fact]
    public void YandexMusicDownloadKeepsExtractorWarnings()
    {
        const string url = "https://music.yandex.ru/album/39688866/track/143540328";
        var request = new YtDlpDownloadRequest(
            url,
            YouTubeDownloadKind.Audio,
            1080,
            null,
            SourceUrl: url
        );

        var arguments = YtDlpArguments.BuildDownload(
            request,
            Options(),
            "/tmp/video/%(id)s.%(ext)s",
            "/tmp/video/title.txt",
            "/tmp/video/format.txt"
        );

        Assert.DoesNotContain("--no-warnings", arguments);
        Assert.Contains("--no-progress", arguments);
        Assert.Equal(url, arguments[^1]);
    }

    [Fact]
    public void DownloadVideoPrefersH264AndAllowsRecode()
    {
        var request = new YtDlpDownloadRequest("dQw4w9WgXcQ", YouTubeDownloadKind.Video, 720, null);

        var arguments = YtDlpArguments.BuildDownload(
            request,
            Options(),
            "/tmp/video/%(id)s.%(ext)s",
            "/tmp/video/title.txt",
            "/tmp/video/format.txt"
        );

        var selector = YtDlpArguments.BuildSelector(request);

        Assert.Contains("bestvideo[height<=720][vcodec^=avc1]+bestaudio[acodec^=mp4a]", selector);
        Assert.Contains("bestvideo[height<=720]+bestaudio", selector);
        Assert.Contains("best[height<=720]", selector);
        Assert.Contains(selector, arguments);
        Assert.Contains("--recode-video", arguments);
    }

    [Fact]
    public void ExplicitFormatIdReplacesSelector()
    {
        var request = new YtDlpDownloadRequest(
            "dQw4w9WgXcQ",
            YouTubeDownloadKind.Video,
            1080,
            "137+140"
        );

        Assert.Equal("137+140", YtDlpArguments.BuildSelector(request));
    }

    [Fact]
    public void VideoOnlyFormatIdMergesBestAudio()
    {
        var request = new YtDlpDownloadRequest(
            "dQw4w9WgXcQ",
            YouTubeDownloadKind.Video,
            1080,
            "137",
            WithAudio: true
        );

        Assert.Equal("137+bestaudio/best", YtDlpArguments.BuildSelector(request));
    }

    [Fact]
    public void EmptyOptionalSettingsAddNoArguments()
    {
        var options = new YouTubeOptions { ProxyUrl = string.Empty, CookiesFile = string.Empty };

        var arguments = YtDlpArguments.BuildMetadata(
            "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
            options
        );

        Assert.DoesNotContain("--proxy", arguments);
        Assert.DoesNotContain("--cookies", arguments);
        Assert.DoesNotContain("--extractor-args", arguments);
    }

    [Fact]
    public void ExplicitCookieSelectionOverridesEnvironmentFallback()
    {
        var options = Options();

        var managed = YtDlpArguments.BuildMetadata(
            "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
            options,
            new CookieFileSelection("/run/cookies/private/active-cookies.txt")
        );
        var none = YtDlpArguments.BuildMetadata(
            "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
            options,
            new CookieFileSelection(null)
        );

        Assert.Equal(
            "/run/cookies/private/active-cookies.txt",
            managed[managed.ToList().IndexOf("--cookies") + 1]
        );
        Assert.DoesNotContain("--cookies", none);
    }

    [Fact]
    public void CookieProbeUsesCandidateCookiesSkipDownloadAndKeepsWarnings()
    {
        var arguments = YtDlpArguments.BuildCookieProbe(
            "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
            Options(),
            "/run/cookies/private/probe/candidate.txt"
        );

        Assert.Contains("--skip-download", arguments);
        Assert.Contains("--dump-single-json", arguments);
        Assert.DoesNotContain("--no-warnings", arguments);
        Assert.Equal(
            "/run/cookies/private/probe/candidate.txt",
            arguments[arguments.ToList().IndexOf("--cookies") + 1]
        );
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", arguments[^1]);
    }
}
