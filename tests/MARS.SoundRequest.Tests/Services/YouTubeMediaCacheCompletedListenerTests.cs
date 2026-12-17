using MARS.Platform.Infrastructure.Events;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Contracts.SoundRequest;
using MARS.Shared.Kernel.Observability;
using MARS.SoundRequest.Application.Configuration;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Host.Services.Messaging;
using MARS.SoundRequest.Infrastructure.Configuration.Spotify;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Infrastructure.Services.Spotify;
using MARS.SoundRequest.Tests.Grpc;
using MARS.TestKit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// Готовность кеша доезжает до трека и до клиентов очереди без polling.
/// </summary>
public class YouTubeMediaCacheCompletedListenerTests : IDisposable
{
    private readonly TestDbContextFactory _factory = new();
    private readonly TestHostApplicationLifetime _lifetime = new();
    private readonly StateManager _stateManager;
    private readonly SoundRequestUserQueue _queue;
    private readonly MainPlayer _player;
    private readonly EventBroadcaster<SoundRequestEvent> _broadcaster = new();
    private readonly SoundRequestNotifier _notifier;
    private readonly YouTubeMediaCacheCompletedListener _listener;
    private bool _started;

    public YouTubeMediaCacheCompletedListenerTests()
    {
        _stateManager = new StateManager(_factory, _lifetime, NullLogger<StateManager>.Instance);
        _queue = new SoundRequestUserQueue(_factory, _lifetime, _stateManager);
        _notifier = new SoundRequestNotifier(_broadcaster);
        _player = new MainPlayer(
            _stateManager,
            _notifier,
            new TrackEventRelay(),
            _queue,
            _factory,
            _lifetime,
            (SpotifyPlaybackService)Stub.Resolve(typeof(SpotifyPlaybackService))!,
            new Mock<IMarsSchemaReady<MediaDbContext>>().Object,
            Options.Create(new SoundRequestConfiguration()),
            Options.Create(new SpotifySoundRequestConfiguration()),
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<MainPlayer>.Instance
        );
        _listener = new YouTubeMediaCacheCompletedListener(
            _factory,
            _player,
            _notifier,
            NullLogger<YouTubeMediaCacheCompletedListener>.Instance
        );
    }

    [Fact]
    public async Task VideoReadyUpdatesTrackAndNotifiesQueue()
    {
        await AddTrackAsync(
            new BaseTrackInfo
            {
                TrackName = "Начало",
                Url = new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"),
                VideoId = "dQw4w9WgXcQ",
                CacheStatus = "queued",
                MediaKind = "audio",
            }
        );
        using var subscription = _broadcaster.Subscribe("listener-test");

        await _listener.Handle(
            Ready("dQw4w9WgXcQ", "video", "/api/MediaStorage/cache/dQw4w9WgXcQ/video.mp4"),
            TestContext.Current.CancellationToken
        );

        var track = await ReadTrackAsync("dQw4w9WgXcQ");
        Assert.Equal("ready", track.CacheStatus);
        Assert.Equal("video", track.MediaKind);
        Assert.Equal("/api/MediaStorage/cache/dQw4w9WgXcQ/video.mp4", track.MediaUrl);

        var message = await subscription.Reader.ReadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(SoundRequestEvent.EventOneofCase.QueueChanged, message.EventCase);
    }

    [Fact]
    public async Task AudioReadyDoesNotOverwriteReadyVideo()
    {
        await AddTrackAsync(
            new BaseTrackInfo
            {
                TrackName = "Начало",
                Url = new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"),
                VideoId = "dQw4w9WgXcQ",
                CacheStatus = "ready",
                MediaKind = "video",
                MediaUrl = "/api/MediaStorage/cache/dQw4w9WgXcQ/video.mp4",
            }
        );

        await _listener.Handle(
            Ready("dQw4w9WgXcQ", "audio", "/api/MediaStorage/cache/dQw4w9WgXcQ/audio.m4a"),
            TestContext.Current.CancellationToken
        );

        var track = await ReadTrackAsync("dQw4w9WgXcQ");
        Assert.Equal("ready", track.CacheStatus);
        Assert.Equal("video", track.MediaKind);
        Assert.Equal("/api/MediaStorage/cache/dQw4w9WgXcQ/video.mp4", track.MediaUrl);
    }

    [Fact]
    public async Task AudioReadyUpdatesQueuedTrack()
    {
        await AddTrackAsync(
            new BaseTrackInfo
            {
                TrackName = "Начало",
                Url = new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"),
                VideoId = "dQw4w9WgXcQ",
                CacheStatus = "downloading",
                MediaKind = "audio",
            }
        );

        await _listener.Handle(
            Ready("dQw4w9WgXcQ", "audio", "/api/MediaStorage/cache/dQw4w9WgXcQ/audio.m4a"),
            TestContext.Current.CancellationToken
        );

        var track = await ReadTrackAsync("dQw4w9WgXcQ");
        Assert.Equal("ready", track.CacheStatus);
        Assert.Equal("audio", track.MediaKind);
        Assert.Equal("/api/MediaStorage/cache/dQw4w9WgXcQ/audio.m4a", track.MediaUrl);
    }

    [Fact]
    public async Task AudioReadyWhileVideoIsPendingKeepsPendingStatus()
    {
        await AddTrackAsync(
            new BaseTrackInfo
            {
                TrackName = "Начало",
                Url = new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"),
                VideoId = "dQw4w9WgXcQ",
                CacheStatus = "queued",
                MediaKind = "video",
            }
        );

        await _listener.Handle(
            Ready("dQw4w9WgXcQ", "audio", "/api/MediaStorage/cache/dQw4w9WgXcQ/audio.m4a"),
            TestContext.Current.CancellationToken
        );

        var track = await ReadTrackAsync("dQw4w9WgXcQ");
        Assert.Equal("queued", track.CacheStatus);
        Assert.Equal("video", track.MediaKind);
        Assert.Equal("/api/MediaStorage/cache/dQw4w9WgXcQ/audio.m4a", track.MediaUrl);
    }

    [Fact]
    public async Task VideoFailureFallsBackToReadyAudio()
    {
        await AddTrackAsync(
            new BaseTrackInfo
            {
                TrackName = "Начало",
                Url = new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"),
                VideoId = "dQw4w9WgXcQ",
                CacheStatus = "queued",
                MediaKind = "video",
                MediaUrl = "/api/MediaStorage/cache/dQw4w9WgXcQ/audio.m4a",
            }
        );

        await _listener.Handle(
            new YouTubeMediaCacheCompletedEvent
            {
                VideoId = "dQw4w9WgXcQ",
                Kind = "video",
                Succeeded = false,
                Status = "failed",
                FailureReason = "yt-dlp down",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            },
            TestContext.Current.CancellationToken
        );

        var track = await ReadTrackAsync("dQw4w9WgXcQ");
        Assert.Equal("ready", track.CacheStatus);
        Assert.Equal("audio", track.MediaKind);
        Assert.Equal("/api/MediaStorage/cache/dQw4w9WgXcQ/audio.m4a", track.MediaUrl);
    }

    [Fact]
    public async Task FailedCacheWithoutAlternativeMarksTrackFailed()
    {
        await AddTrackAsync(
            new BaseTrackInfo
            {
                TrackName = "Начало",
                Url = new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"),
                VideoId = "dQw4w9WgXcQ",
                CacheStatus = "queued",
                MediaKind = "audio",
            }
        );

        await _listener.Handle(
            new YouTubeMediaCacheCompletedEvent
            {
                VideoId = "dQw4w9WgXcQ",
                Kind = "audio",
                Succeeded = false,
                Status = "failed",
                FailureReason = "yt-dlp down",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            },
            TestContext.Current.CancellationToken
        );

        var track = await ReadTrackAsync("dQw4w9WgXcQ");
        Assert.Equal("failed", track.CacheStatus);
        Assert.Null(track.MediaUrl);
    }

    [Fact]
    public async Task FailedVideoDoesNotClearReadyAudio()
    {
        await AddTrackAsync(
            new BaseTrackInfo
            {
                TrackName = "Начало",
                Url = new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"),
                VideoId = "dQw4w9WgXcQ",
                CacheStatus = "ready",
                MediaKind = "audio",
                MediaUrl = "/api/MediaStorage/cache/dQw4w9WgXcQ/audio.m4a",
            }
        );

        await _listener.Handle(
            new YouTubeMediaCacheCompletedEvent
            {
                VideoId = "dQw4w9WgXcQ",
                Kind = "video",
                Succeeded = false,
                Status = "failed",
                FailureReason = "yt-dlp down",
                CompletedAtUtc = DateTimeOffset.UtcNow,
            },
            TestContext.Current.CancellationToken
        );

        var track = await ReadTrackAsync("dQw4w9WgXcQ");
        Assert.Equal("ready", track.CacheStatus);
        Assert.Equal("audio", track.MediaKind);
        Assert.Equal("/api/MediaStorage/cache/dQw4w9WgXcQ/audio.m4a", track.MediaUrl);
    }

    /// <summary>
    /// Оверлей читает трек из PlayerStateChange. Готовность кеша должна прийти
    /// именно этим событием, а не только QueueChanged.
    /// </summary>
    [Fact]
    public async Task ReadyCachePublishesPlayerStateWithMediaUrl()
    {
        await StartPlayerAsync();
        const string videoId = "dQw4w9WgXcQ";
        const string mediaUrl = "/api/MediaStorage/cache/dQw4w9WgXcQ/audio.m4a";
        var queueItem = await AddTrackAsync(
            new BaseTrackInfo
            {
                TrackName = "Начало",
                Url = new Uri($"https://www.youtube.com/watch?v={videoId}"),
                VideoId = videoId,
                CacheStatus = "queued",
                MediaKind = "audio",
            }
        );
        await _player.PlayAsync(queueItem, TestContext.Current.CancellationToken);

        using var subscription = _broadcaster.Subscribe("listener-test");
        await _listener.Handle(
            Ready(videoId, "audio", mediaUrl),
            TestContext.Current.CancellationToken
        );

        var playerState = await ReadPlayerStateEventAsync(subscription);
        var track = playerState.CurrentQueueItem?.Track;

        Assert.NotNull(track);
        Assert.Equal(mediaUrl, track.MediaUrl);
        Assert.Equal("ready", track.CacheStatus);
        Assert.Equal("audio", track.MediaKind);
    }

    /// <summary>
    /// Аудио уже играло, следом пришло видео: PlayerStateChange обязан сменить
    /// mediaUrl и mediaKind, иначе оверлей остался бы в аудиорежиме.
    /// </summary>
    [Fact]
    public async Task VideoReadyAfterAudioUpdatesPlayerState()
    {
        await StartPlayerAsync();
        const string videoId = "dQw4w9WgXcQ";
        const string audioUrl = "/api/MediaStorage/cache/dQw4w9WgXcQ/audio.m4a";
        const string videoUrl = "/api/MediaStorage/cache/dQw4w9WgXcQ/video.mp4";
        var queueItem = await AddTrackAsync(
            new BaseTrackInfo
            {
                TrackName = "Начало",
                Url = new Uri($"https://www.youtube.com/watch?v={videoId}"),
                VideoId = videoId,
                CacheStatus = "ready",
                MediaKind = "audio",
                MediaUrl = audioUrl,
            }
        );
        await _player.PlayAsync(queueItem, TestContext.Current.CancellationToken);

        using var subscription = _broadcaster.Subscribe("listener-test");
        await _listener.Handle(
            Ready(videoId, "video", videoUrl),
            TestContext.Current.CancellationToken
        );

        var playerState = await ReadPlayerStateEventAsync(subscription);
        var track = playerState.CurrentQueueItem?.Track;

        Assert.NotNull(track);
        Assert.Equal(videoUrl, track.MediaUrl);
        Assert.Equal("ready", track.CacheStatus);
        Assert.Equal("video", track.MediaKind);
    }

    public void Dispose()
    {
        if (_started)
        {
            ((IHostedService)_player).StopAsync(CancellationToken.None).GetAwaiter().GetResult();
        }

        _player.Dispose();
        _stateManager.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task StartPlayerAsync()
    {
        if (_started)
        {
            return;
        }

        await _stateManager.InitializeAsync();
        await ((IHostedService)_player).StartAsync(TestContext.Current.CancellationToken);
        _started = true;
    }

    private async Task<PlayerStateSnapshot> ReadPlayerStateEventAsync(
        EventSubscription<SoundRequestEvent> subscription
    )
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        for (var attempt = 0; attempt < 4; attempt++)
        {
            var message = await subscription.Reader.ReadAsync(cancellationToken);

            if (message.EventCase == SoundRequestEvent.EventOneofCase.PlayerStateChange)
            {
                return message.PlayerStateChange!;
            }
        }

        throw new InvalidOperationException("PlayerStateChange не был опубликован");
    }

    private static YouTubeMediaCacheCompletedEvent Ready(
        string videoId,
        string kind,
        string mediaUrl
    ) =>
        new()
        {
            VideoId = videoId,
            Kind = kind,
            Succeeded = true,
            Status = "ready",
            MediaUrl = mediaUrl,
            CompletedAtUtc = DateTimeOffset.UtcNow,
        };

    private async Task<QueueItem> AddTrackAsync(BaseTrackInfo track)
    {
        return await _queue.AddToQueueAsync(track, "viewer", DateTime.UtcNow);
    }

    private async Task<BaseTrackInfo> ReadTrackAsync(string videoId)
    {
        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );

        return await db.Tracks.SingleAsync(
            track => track.VideoId == videoId,
            TestContext.Current.CancellationToken
        );
    }
}
