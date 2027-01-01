using System.Text;
using System.Text.Json;
using MARS.Platform.Infrastructure.Events;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Constants.SoundRequest;
using MARS.Shared.Contracts.SoundRequest;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using MARS.SoundRequest.Api.Controllers;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Tests.Grpc;
using MARS.SoundRequest.Tests.Support;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using BaseTrackInfo = MARS.SoundRequest.Domain.Entities.BaseTrackInfo;

namespace MARS.SoundRequest.Tests.Controllers;

/// <summary>
/// REST-граница эфемерного браузерного трека: валидация запроса и выдача
/// <c>browserTrack</c> только когда SoundRequest пуст.
/// </summary>
public class BrowserTrackControllerTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 3, 15, 10, 30, 0, TimeSpan.Zero);

    private readonly TestDbContextFactory _factory = new();
    private readonly TestHostApplicationLifetime _lifetime = new();
    private readonly ManualTimeProvider _time = new(Start);
    private readonly StateManager _stateManager;
    private readonly SoundRequestUserQueue _queue;
    private readonly BrowserTrackStore _store;
    private readonly BrowserTrackPresentation _presentation;
    private readonly BrowserTrackStateService _stateService;
    private readonly MainPlayer _player;
    private readonly SoundRequestController _controller;
    private bool _started;

    public BrowserTrackControllerTests()
    {
        using (var database = _factory.CreateDbContext())
        {
            database.Database.EnsureCreated();
            database.Tracks.RemoveRange(database.Tracks);
            database.QueueItems.RemoveRange(database.QueueItems);
            database.PlayerStates.RemoveRange(database.PlayerStates);
            database.SaveChanges();
        }

        _stateManager = new StateManager(_factory, _lifetime, NullLogger<StateManager>.Instance);
        _queue = new SoundRequestUserQueue(_factory, _lifetime, _stateManager);
        _store = new BrowserTrackStore(_time);
        _presentation = new BrowserTrackPresentation(_store, _queue);
        _stateService = new BrowserTrackStateService(_store, _presentation, _stateManager);
        _player = new MainPlayer(
            _stateManager,
            new SoundRequestNotifier(new EventBroadcaster<SoundRequestEvent>()),
            new TrackEventRelay(),
            _queue,
            _factory,
            _lifetime,
            new Mock<IMarsSchemaReady<MediaDbContext>>().Object,
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<MainPlayer>.Instance,
            Mock.Of<IYouTubeMediaCache>(),
            _presentation
        );
        _controller = new SoundRequestController(
            _player,
            null!,
            _queue,
            null!,
            NullLogger<SoundRequestController>.Instance,
            _stateService
        );
    }

    public void Dispose()
    {
        if (_started)
        {
            ((IHostedService)_player).StopAsync(CancellationToken.None).GetAwaiter().GetResult();
        }

        _stateManager.Dispose();
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Accepted_report_is_exposed_when_sound_request_is_empty()
    {
        await StartAsync();
        await MakeSoundRequestEmptyAsync();

        var result = await PostBrowserTrackAsync(ValidJson());

        Assert.True(result.Success, result.ErrorMessage);
        var state = Unwrap(_controller.GetPlayerState()).Result!;
        Assert.NotNull(state.BrowserTrack);
        var track = state.BrowserTrack!;
        Assert.Equal(BrowserTrackConstants.SourceYouTube, track.Source);
        Assert.Equal("Song", track.Title);
        Assert.Equal("Artist", track.Artist);
        Assert.Equal("Album", track.Album);
        Assert.Equal("https://example.test/art.jpg", track.ArtworkUrl);
        Assert.Equal("https://example.test/watch?v=1", track.Url);
        Assert.Equal(180.5, track.DurationSeconds);
        Assert.Equal(12.25, track.PositionSeconds);
        Assert.Equal(Start.UtcDateTime.ToString("O"), track.ReportedAtUtc);
    }

    [Fact]
    public async Task Browser_track_json_has_exact_contract_fields()
    {
        await StartAsync();
        await MakeSoundRequestEmptyAsync();
        await PostBrowserTrackAsync(ValidJson());

        var state = Unwrap(_controller.GetPlayerState()).Result!;
        var json = JsonSerializer.Serialize(
            state,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
        );
        using var document = JsonDocument.Parse(json);
        var track = document.RootElement.GetProperty("browserTrack");

        Assert.Equal(
            [
                "source",
                "title",
                "artist",
                "album",
                "artworkUrl",
                "url",
                "durationSeconds",
                "positionSeconds",
                "reportedAtUtc",
            ],
            track.EnumerateObject().Select(property => property.Name)
        );
        Assert.Equal(JsonValueKind.String, track.GetProperty("reportedAtUtc").ValueKind);
        Assert.Equal(JsonValueKind.Number, track.GetProperty("durationSeconds").ValueKind);
    }

    [Fact]
    public async Task Browser_track_is_null_when_player_is_stopped()
    {
        await StartAsync();

        await PostBrowserTrackAsync(ValidJson());

        var state = Unwrap(_controller.GetPlayerState()).Result!;
        Assert.Equal(PlaybackState.Stopped, state.State);
        Assert.Null(state.BrowserTrack);
    }

    [Fact]
    public async Task Browser_track_is_null_when_queue_has_items()
    {
        await StartAsync();
        await MakeSoundRequestEmptyAsync();
        await _queue.AddToQueueAsync(Track("queued"), "viewer", DateTime.UtcNow);

        await PostBrowserTrackAsync(ValidJson());

        var state = Unwrap(_controller.GetPlayerState()).Result!;
        Assert.Null(state.CurrentQueueItem);
        Assert.Null(state.BrowserTrack);
    }

    [Fact]
    public async Task Browser_track_is_null_when_current_track_exists()
    {
        await StartAsync();
        var current = new QueueItem
        {
            Id = Guid.NewGuid(),
            TrackId = Guid.NewGuid(),
            Track = Track("current"),
            QueueOrder = 0,
            RequestedByTwitchId = "viewer",
        };
        await _stateManager.StartPlayingAsync(current, notify: false);

        await PostBrowserTrackAsync(ValidJson());

        var state = Unwrap(_controller.GetPlayerState()).Result!;
        Assert.NotNull(state.CurrentQueueItem);
        Assert.Null(state.BrowserTrack);
    }

    [Fact]
    public async Task Report_is_retained_while_non_empty_and_shown_when_empty()
    {
        await StartAsync();
        await MakeSoundRequestEmptyAsync();
        var queued = await _queue.AddToQueueAsync(Track("queued"), "viewer", DateTime.UtcNow);

        await PostBrowserTrackAsync(ValidJson());
        Assert.Null(Unwrap(_controller.GetPlayerState()).Result!.BrowserTrack);

        await _queue.RemoveFromQueueAsync(queued.Id);

        Assert.NotNull(Unwrap(_controller.GetPlayerState()).Result!.BrowserTrack);
    }

    [Fact]
    public async Task Browser_track_hides_after_ttl()
    {
        await StartAsync();
        await MakeSoundRequestEmptyAsync();
        await PostBrowserTrackAsync(ValidJson());

        _time.Advance(TimeSpan.FromSeconds(BrowserTrackConstants.TtlSeconds));
        Assert.NotNull(Unwrap(_controller.GetPlayerState()).Result!.BrowserTrack);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Null(Unwrap(_controller.GetPlayerState()).Result!.BrowserTrack);
    }

    [Fact]
    public async Task Clear_with_matching_tab_and_started_at_removes_track()
    {
        await StartAsync();
        await MakeSoundRequestEmptyAsync();
        await PostBrowserTrackAsync(ValidJson());
        Assert.NotNull(Unwrap(_controller.GetPlayerState()).Result!.BrowserTrack);

        var result = await PostBrowserTrackAsync(
            ValidJson(playing: false, title: null, startedAt: 1700000000000)
        );

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Null(Unwrap(_controller.GetPlayerState()).Result!.BrowserTrack);
    }

    [Fact]
    public async Task Clear_with_other_tab_is_accepted_but_ignored()
    {
        await StartAsync();
        await MakeSoundRequestEmptyAsync();
        await PostBrowserTrackAsync(ValidJson());
        Assert.NotNull(Unwrap(_controller.GetPlayerState()).Result!.BrowserTrack);

        var result = await PostBrowserTrackAsync(
            ValidJson(playing: false, title: null, tabId: "other-tab")
        );

        Assert.True(result.Success, result.ErrorMessage);
        Assert.NotNull(Unwrap(_controller.GetPlayerState()).Result!.BrowserTrack);
    }

    [Fact]
    public async Task Stale_report_is_accepted_but_ignored()
    {
        await StartAsync();
        await MakeSoundRequestEmptyAsync();
        await PostBrowserTrackAsync(ValidJson(startedAt: 2000, title: "Newest"));
        Assert.Equal("Newest", Unwrap(_controller.GetPlayerState()).Result!.BrowserTrack!.Title);

        var result = await PostBrowserTrackAsync(
            ValidJson(startedAt: 1000, tabId: "other-tab", title: "Stale")
        );

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal("Newest", Unwrap(_controller.GetPlayerState()).Result!.BrowserTrack!.Title);
    }

    [Fact]
    public async Task Playing_false_allows_missing_title_and_optional_fields()
    {
        await StartAsync();
        await MakeSoundRequestEmptyAsync();

        var result = await PostBrowserTrackAsync(
            """
            {
              "source": "soundcloud",
              "title": null,
              "playing": false,
              "tabId": "tab-1",
              "startedAt": 1700000000000
            }
            """
        );

        Assert.True(result.Success, result.ErrorMessage);
    }

    [Fact]
    public async Task Non_json_content_type_is_rejected()
    {
        await StartAsync();

        var result = await PostBrowserTrackAsync(ValidJson(), "text/plain");

        Assert.False(result.Success);
        Assert.Contains("application/json", result.ErrorMessage);
    }

    [Fact]
    public async Task Empty_body_is_rejected()
    {
        await StartAsync();

        var result = await PostBrowserTrackAsync("");

        Assert.False(result.Success);
        Assert.Contains("Пустое", result.ErrorMessage);
    }

    [Fact]
    public async Task Malformed_json_is_rejected_with_failed_envelope()
    {
        await StartAsync();

        var result = await PostBrowserTrackAsync("{not-json");

        Assert.False(result.Success);
        Assert.Equal("Некорректный JSON", result.ErrorMessage);
    }

    [Fact]
    public async Task Oversized_body_is_rejected()
    {
        await StartAsync();
        var oversized = new string(' ', BrowserTrackConstants.MaxRequestBytes + 1);

        var result = await PostBrowserTrackAsync(oversized);

        Assert.False(result.Success);
        Assert.Contains("Слишком большой", result.ErrorMessage);
    }

    [Fact]
    public async Task Oversized_title_is_rejected()
    {
        await StartAsync();

        var result = await PostBrowserTrackAsync(
            ValidJson(title: new string('a', BrowserTrackConstants.MaxTextLength + 1))
        );

        Assert.False(result.Success);
    }

    [Theory]
    [InlineData(
        """{"source":"spotify","title":"Song","playing":true,"tabId":"tab-1","startedAt":1}"""
    )]
    [InlineData("""{"source":"youtube","title":"","playing":true,"tabId":"tab-1","startedAt":1}""")]
    [InlineData(
        """{"source":"youtube","title":null,"playing":true,"tabId":"tab-1","startedAt":1}"""
    )]
    [InlineData("""{"source":"youtube","title":"Song","playing":true,"tabId":"","startedAt":1}""")]
    [InlineData("""{"source":"youtube","title":"Song","playing":true,"startedAt":1}""")]
    [InlineData("""{"source":"youtube","title":"Song","playing":true,"tabId":"tab-1"}""")]
    [InlineData(
        """{"source":"youtube","title":"Song","playing":true,"tabId":"tab-1","startedAt":0}"""
    )]
    [InlineData(
        """{"source":"youtube","title":"Song","playing":true,"tabId":"tab-1","startedAt":-1}"""
    )]
    [InlineData(
        """{"source":"youtube","title":"Song","playing":true,"tabId":"tab-1","startedAt":1.5}"""
    )]
    [InlineData(
        """{"source":"youtube","title":"Song","playing":true,"tabId":"tab-1","startedAt":1,"durationSeconds":0}"""
    )]
    [InlineData(
        """{"source":"youtube","title":"Song","playing":true,"tabId":"tab-1","startedAt":1,"durationSeconds":-1}"""
    )]
    [InlineData(
        """{"source":"youtube","title":"Song","playing":true,"tabId":"tab-1","startedAt":1,"durationSeconds":1e12}"""
    )]
    [InlineData(
        """{"source":"youtube","title":"Song","playing":true,"tabId":"tab-1","startedAt":1,"positionSeconds":-1}"""
    )]
    [InlineData(
        """{"source":"youtube","title":"Song","playing":true,"tabId":"tab-1","startedAt":1,"url":"ftp://example.test/a"}"""
    )]
    [InlineData(
        """{"source":"youtube","title":"Song","playing":true,"tabId":"tab-1","startedAt":1,"artworkUrl":"not-a-url"}"""
    )]
    [InlineData(
        """{"source":"youtube","title":"Song","playing":true,"tabId":"tab-1","startedAt":1,"url":"javascript:alert(1)"}"""
    )]
    [InlineData(
        """{"source":"youtube","title":"Song","playing":true,"tabId":"tab-1","startedAt":1,"positionSeconds":"NaN"}"""
    )]
    [InlineData(
        """{"source":"youtube","title":"Song","playing":true,"tabId":"tab-1","startedAt":1,"durationSeconds":1e400}"""
    )]
    [InlineData("""{"source":"youtube","title":"Song","tabId":"tab-1","startedAt":1}""")]
    public async Task Invalid_report_is_rejected_with_failed_envelope(string json)
    {
        await StartAsync();

        var result = await PostBrowserTrackAsync(json);

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    private static string ValidJson(
        string source = BrowserTrackConstants.SourceYouTube,
        string? title = "Song",
        bool playing = true,
        string tabId = "tab-1",
        long startedAt = 1700000000000
    )
    {
        var payload = new
        {
            source,
            title,
            artist = "Artist",
            album = "Album",
            artworkUrl = "https://example.test/art.jpg",
            url = "https://example.test/watch?v=1",
            durationSeconds = 180.5,
            positionSeconds = 12.25,
            playing,
            tabId,
            startedAt,
        };

        return JsonSerializer.Serialize(
            payload,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
        );
    }

    private async Task<OperationResult> PostBrowserTrackAsync(
        string json,
        string contentType = "application/json"
    )
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                Request =
                {
                    ContentType = contentType,
                    ContentLength = bytes.Length,
                    Body = new MemoryStream(bytes),
                },
            },
        };

        var action = await _controller.ReportBrowserTrack(TestContext.Current.CancellationToken);
        var ok = Assert.IsType<OkObjectResult>(action.Result);
        return Assert.IsType<OperationResult>(ok.Value);
    }

    private async Task MakeSoundRequestEmptyAsync() =>
        await _stateManager.SetPlaybackStateAsync(PlaybackState.Playing, notify: false);

    private static BaseTrackInfo Track(string name) =>
        new()
        {
            TrackName = name,
            Url = new Uri($"https://mars.example.org/{name}"),
            VideoId = Guid.NewGuid().ToString("N"),
        };

    private static OperationResult<PlayerState> Unwrap(
        ActionResult<OperationResult<PlayerState>> action
    )
    {
        var ok = Assert.IsType<OkObjectResult>(action.Result);
        return Assert.IsType<OperationResult<PlayerState>>(ok.Value);
    }

    private async Task StartAsync()
    {
        if (_started)
        {
            return;
        }

        await _stateManager.InitializeAsync();
        await ((IHostedService)_player).StartAsync(TestContext.Current.CancellationToken);
        _started = true;
    }
}
