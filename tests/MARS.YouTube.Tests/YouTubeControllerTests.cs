using MARS.Shared.Contracts.YouTube.Rest;
using MARS.YouTube.Api.Rest.Controllers;
using MARS.YouTube.Application.Models;
using MARS.YouTube.Application.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MARS.YouTube.Tests;

public class YouTubeControllerTests
{
    private const string VideoId = "dQw4w9WgXcQ";

    [Fact]
    public async Task SearchReturnsDtoList()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var service = new StubService
        {
            SearchResult = [new YouTubeSearchItemDto(VideoId, "Title", "Author", 10, null, "url")],
        };
        var controller = Create(service);

        var result = await controller.Search("query", 10, cancellationToken);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<YouTubeSearchItemDto>>(ok.Value));
    }

    [Fact]
    public async Task SearchRejectsEmptyQuery()
    {
        var controller = Create(new StubService());

        var result = await controller.Search(" ", 10, TestContext.Current.CancellationToken);

        AssertProblem(result.Result, 400);
    }

    [Fact]
    public async Task VideoEndpointsValidateVideoId()
    {
        var controller = Create(new StubService());
        var cancellationToken = TestContext.Current.CancellationToken;

        AssertProblem((await controller.GetVideo("short", cancellationToken)).Result, 400);
        AssertProblem((await controller.GetFormats("short", cancellationToken)).Result, 400);
    }

    [Fact]
    public async Task VideoAndFormatsMapContract()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var service = new StubService
        {
            Video = new YouTubeVideoDto(VideoId, "Title", "Author", 10, null, "url", false),
            Formats = new YouTubeFormatsDto([], []),
        };
        var controller = Create(service);

        var video = await controller.GetVideo(VideoId, cancellationToken);
        var formats = await controller.GetFormats(VideoId, cancellationToken);

        Assert.IsType<OkObjectResult>(video.Result);
        Assert.IsType<OkObjectResult>(formats.Result);
    }

    [Fact]
    public async Task FileStreamsTempFileAndSetsHeaders()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Root, "video.mp4");
        await File.WriteAllTextAsync(path, "media", cancellationToken);
        var service = new StubService
        {
            Media = new YouTubeMediaFile(
                path,
                directory.Root,
                "video/mp4",
                VideoId,
                "137+140",
                "Never Gonna Give You Up"
            ),
        };
        var controller = Create(service);

        var result = await controller.GetFile(
            VideoId,
            "video",
            1080,
            null,
            withAudio: false,
            cancellationToken
        );

        var file = Assert.IsType<FileStreamResult>(result);
        Assert.Equal("video/mp4", file.ContentType);
        Assert.True(file.EnableRangeProcessing);
        Assert.Equal(VideoId, controller.Response.Headers["X-YouTube-Video-Id"]);
        Assert.Equal("137+140", controller.Response.Headers["X-YouTube-Format-Id"]);
        Assert.Equal(
            Uri.EscapeDataString("Never Gonna Give You Up"),
            controller.Response.Headers["X-YouTube-Title"]
        );
        Assert.Equal(
            (VideoId, YouTubeDownloadKind.Video, 1080, (string?)null, false),
            service.LastDownloadRequest
        );

        file.FileStream.Dispose();
    }

    [Fact]
    public async Task FileOpenFailureRemovesTemporaryDirectory()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Root, "missing.mp4");
        var service = new StubService
        {
            Media = new YouTubeMediaFile(
                path,
                directory.Root,
                "video/mp4",
                VideoId,
                "137",
                "Title"
            ),
        };
        var controller = Create(service);

        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            controller.GetFile(
                VideoId,
                "video",
                1080,
                null,
                withAudio: false,
                TestContext.Current.CancellationToken
            )
        );

        Assert.False(Directory.Exists(directory.Root));
    }

    [Fact]
    public async Task FileRejectsInvalidKindAndHeight()
    {
        var controller = Create(new StubService());
        var cancellationToken = TestContext.Current.CancellationToken;

        AssertProblem(
            await controller.GetFile(
                VideoId,
                "other",
                1080,
                null,
                withAudio: false,
                cancellationToken
            ),
            400
        );
        AssertProblem(
            await controller.GetFile(
                VideoId,
                "video",
                1,
                null,
                withAudio: false,
                cancellationToken
            ),
            400
        );
    }

    [Fact]
    public async Task ResolveMediaValidatesUrlAndMapsPayload()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var service = new StubService
        {
            MediaResult = new YtDlpMediaDto(
                VideoId,
                "Track",
                "Artist",
                42,
                "https://i1.sndcdn.com/artworks.jpg",
                "https://soundcloud.com/artist/track",
                false
            ),
        };
        var controller = Create(service);

        AssertProblem((await controller.ResolveMedia(" ", cancellationToken)).Result, 400);

        var result = await controller.ResolveMedia(
            "https://soundcloud.com/artist/track",
            cancellationToken
        );
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var media = Assert.IsType<YtDlpMediaDto>(ok.Value);
        Assert.Equal(VideoId, media.MediaId);
        Assert.Equal("https://soundcloud.com/artist/track", media.Url);
    }

    [Fact]
    public async Task ResolveMediaPlaylistValidatesUrlAndMapsItems()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var service = new StubService
        {
            MediaPlaylistResult =
            [
                new YtDlpPlaylistItemDto(
                    VideoId,
                    "Track",
                    "Artist",
                    42,
                    null,
                    "https://soundcloud.com/artist/track"
                ),
            ],
        };
        var controller = Create(service);

        AssertProblem(
            (await controller.ResolveMediaPlaylist(null, 10, cancellationToken)).Result,
            400
        );

        var result = await controller.ResolveMediaPlaylist(
            "https://soundcloud.com/artist/sets/list",
            25,
            cancellationToken
        );
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var items = Assert.IsAssignableFrom<IReadOnlyList<YtDlpPlaylistItemDto>>(ok.Value);
        Assert.Equal("https://soundcloud.com/artist/track", Assert.Single(items).Url);
        Assert.Equal(
            ("https://soundcloud.com/artist/sets/list", 25),
            service.LastMediaPlaylistRequest
        );
    }

    [Fact]
    public async Task MediaFileStreamsTempFileAndSetsHeaders()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Root, "track.m4a");
        await File.WriteAllTextAsync(path, "media", cancellationToken);
        var service = new StubService
        {
            Media = new YouTubeMediaFile(
                path,
                directory.Root,
                "audio/mp4",
                "https://soundcloud.com/artist/track",
                "hls_aac_160k",
                "Flickermood"
            ),
        };
        var controller = Create(service);

        var result = await controller.GetMediaFile(
            "https://soundcloud.com/artist/track",
            "audio",
            144,
            " hls_aac_160k ",
            withAudio: true,
            cancellationToken
        );

        var file = Assert.IsType<FileStreamResult>(result);
        Assert.Equal("audio/mp4", file.ContentType);
        Assert.True(file.EnableRangeProcessing);
        Assert.Equal(
            "https://soundcloud.com/artist/track",
            controller.Response.Headers["X-YouTube-Video-Id"]
        );
        Assert.Equal("hls_aac_160k", controller.Response.Headers["X-YouTube-Format-Id"]);
        Assert.Equal(
            (
                "https://soundcloud.com/artist/track",
                YouTubeDownloadKind.Audio,
                144,
                "hls_aac_160k",
                true
            ),
            service.LastDownloadMediaRequest
        );

        file.FileStream.Dispose();
    }

    [Fact]
    public async Task MediaFileValidatesUrlKindAndHeight()
    {
        var controller = Create(new StubService());
        var cancellationToken = TestContext.Current.CancellationToken;

        AssertProblem(
            await controller.GetMediaFile(
                " ",
                "audio",
                1080,
                null,
                withAudio: false,
                cancellationToken
            ),
            400
        );
        AssertProblem(
            await controller.GetMediaFile(
                "https://soundcloud.com/artist/track",
                "other",
                1080,
                null,
                withAudio: false,
                cancellationToken
            ),
            400
        );
        AssertProblem(
            await controller.GetMediaFile(
                "https://soundcloud.com/artist/track",
                "audio",
                4321,
                null,
                withAudio: false,
                cancellationToken
            ),
            400
        );
    }

    [Fact]
    public async Task PlaylistEndpointsValidateAndMap()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var service = new StubService
        {
            PlaylistsResult = [new YouTubePlaylistItemDto("PL1", "List", "Owner", "url")],
            PlaylistVideosResult =
            [
                new YouTubeSearchItemDto(VideoId, "Title", "Author", 10, null, "url"),
            ],
        };
        var controller = Create(service);

        AssertProblem((await controller.SearchPlaylists(null, 10, cancellationToken)).Result, 400);
        AssertProblem(
            (await controller.GetPlaylistVideos(null, 10, cancellationToken)).Result,
            400
        );
        Assert.IsType<OkObjectResult>(
            (await controller.SearchPlaylists("lofi", 10, cancellationToken)).Result
        );
        Assert.IsType<OkObjectResult>(
            (
                await controller.GetPlaylistVideos(
                    "https://www.youtube.com/playlist?list=PL1",
                    10,
                    cancellationToken
                )
            ).Result
        );
    }

    [Fact]
    public void StatusReturnsDto()
    {
        var controller = Create(new StubService());

        var result = controller.GetStatus();

        Assert.IsType<OkObjectResult>(result.Result);
    }

    private static YouTubeController Create(StubService service)
    {
        var controller = new YouTubeController(service)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        return controller;
    }

    private static void AssertProblem(IActionResult? result, int statusCode)
    {
        var objectResult = Assert.IsType<ObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(objectResult.Value);

        Assert.Equal(statusCode, objectResult.StatusCode);
        Assert.Equal(statusCode, problem.Status);
    }

    private sealed class StubService : IYouTubeService
    {
        public IReadOnlyList<YouTubeSearchItemDto> SearchResult { get; set; } = [];

        public IReadOnlyList<YouTubePlaylistItemDto> PlaylistsResult { get; set; } = [];

        public IReadOnlyList<YouTubeSearchItemDto> PlaylistVideosResult { get; set; } = [];

        public YouTubeVideoDto Video { get; set; } =
            new(VideoId, "Title", "Author", 10, null, "url", false);

        public YouTubeFormatsDto Formats { get; set; } = new([], []);

        public YouTubeMediaFile Media { get; set; } =
            new("/tmp/video.mp4", "/tmp", "video/mp4", VideoId, "137", "Title");

        public YtDlpMediaDto MediaResult { get; set; } =
            new(VideoId, "Title", "Author", 10, null, "https://soundcloud.com/a/b", false);

        public IReadOnlyList<YtDlpPlaylistItemDto> MediaPlaylistResult { get; set; } = [];

        public (string Url, int Limit)? LastMediaPlaylistRequest { get; private set; }

        public (
            string VideoId,
            YouTubeDownloadKind Kind,
            int MaxHeight,
            string? FormatId,
            bool WithAudio
        )? LastDownloadRequest { get; private set; }

        public (
            string Url,
            YouTubeDownloadKind Kind,
            int MaxHeight,
            string? FormatId,
            bool WithAudio
        )? LastDownloadMediaRequest { get; private set; }

        public Task<IReadOnlyList<YouTubeSearchItemDto>> SearchAsync(
            string query,
            int limit,
            CancellationToken cancellationToken
        ) => Task.FromResult(SearchResult);

        public Task<YouTubeVideoDto> GetVideoAsync(
            string videoId,
            CancellationToken cancellationToken
        ) => Task.FromResult(Video);

        public Task<YouTubeFormatsDto> GetFormatsAsync(
            string videoId,
            CancellationToken cancellationToken
        ) => Task.FromResult(Formats);

        public Task<YouTubeMediaFile> DownloadAsync(
            string videoId,
            YouTubeDownloadKind kind,
            int maxHeight,
            string? formatId,
            bool withAudio,
            CancellationToken cancellationToken
        )
        {
            LastDownloadRequest = (videoId, kind, maxHeight, formatId, withAudio);

            return Task.FromResult(Media);
        }

        public Task<IReadOnlyList<YouTubePlaylistItemDto>> SearchPlaylistsAsync(
            string query,
            int limit,
            CancellationToken cancellationToken
        ) => Task.FromResult(PlaylistsResult);

        public Task<IReadOnlyList<YouTubeSearchItemDto>> GetPlaylistVideosAsync(
            string playlistUrl,
            int limit,
            CancellationToken cancellationToken
        ) => Task.FromResult(PlaylistVideosResult);

        public Task<YtDlpMediaDto> ResolveMediaAsync(
            string url,
            CancellationToken cancellationToken
        ) => Task.FromResult(MediaResult);

        public Task<IReadOnlyList<YtDlpPlaylistItemDto>> ResolveMediaPlaylistAsync(
            string url,
            int limit,
            CancellationToken cancellationToken
        )
        {
            LastMediaPlaylistRequest = (url, limit);

            return Task.FromResult(MediaPlaylistResult);
        }

        public Task<YouTubeMediaFile> DownloadMediaAsync(
            string url,
            YouTubeDownloadKind kind,
            int maxHeight,
            string? formatId,
            bool withAudio,
            CancellationToken cancellationToken
        )
        {
            LastDownloadMediaRequest = (url, kind, maxHeight, formatId, withAudio);

            return Task.FromResult(Media);
        }

        public YouTubeStatusDto GetStatus() => new("2026.01.01", "stable", null, null, false);
    }
}
