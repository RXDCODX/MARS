using MARS.Platform.Infrastructure.Events;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Shared.Contracts.SoundRequest;
using MARS.Shared.Kernel.Observability;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Host.Services.Caching;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Tests.Grpc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.SoundRequest.Tests.Services;

public sealed class YouTubeCacheStateApplierTests : IDisposable
{
    private readonly TestDbContextFactory _factory = new();
    private readonly TestHostApplicationLifetime _lifetime = new();
    private readonly StateManager _stateManager;
    private readonly SoundRequestNotifier _notifier;

    public YouTubeCacheStateApplierTests()
    {
        _notifier = new SoundRequestNotifier(new EventBroadcaster<SoundRequestEvent>());
        _stateManager = new StateManager(_factory, _lifetime, NullLogger<StateManager>.Instance);
    }

    public void Dispose()
    {
        _stateManager.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task CompletionAppliesMediaAndRemovalResetsTrackFields()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using (var cleanup = await _factory.CreateDbContextAsync(cancellationToken))
        {
            await cleanup.QueueItems.ExecuteDeleteAsync(cancellationToken);
            await cleanup.Tracks.ExecuteDeleteAsync(cancellationToken);
            await cleanup.PlayerStates.ExecuteDeleteAsync(cancellationToken);
        }

        var track = new BaseTrackInfo
        {
            Id = Guid.NewGuid(),
            TrackName = "Трек",
            Url = new Uri("https://www.youtube.com/watch?v=vid00000000"),
            VideoId = "vid00000000",
            CacheStatus = "queued",
        };
        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            db.Tracks.Add(track);
            await db.SaveChangesAsync(cancellationToken);
        }

        var queue = new SoundRequestUserQueue(_factory, _lifetime, _stateManager);
        var player = new MainPlayer(
            _stateManager,
            _notifier,
            new TrackEventRelay(),
            queue,
            _factory,
            _lifetime,
            new Mock<IMarsSchemaReady<MediaDbContext>>().Object,
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<MainPlayer>.Instance
        );
        var relay = new YouTubeCacheRelay();
        var applier = new YouTubeCacheStateApplier(
            _factory,
            player,
            _notifier,
            relay,
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<YouTubeCacheStateApplier>.Instance
        );

        await applier.StartAsync(cancellationToken);
        try
        {
            const string mediaUrl = "/api/SoundRequest/cache/vid00000000/video.mp4";
            await relay.NotifyCompletedAsync(
                new YouTubeCacheCompletion(
                    "vid00000000",
                    YouTubeMediaKind.Video,
                    true,
                    mediaUrl,
                    null
                )
            );

            await using (var verify = await _factory.CreateDbContextAsync(cancellationToken))
            {
                var stored = await verify
                    .Tracks.AsNoTracking()
                    .SingleAsync(item => item.Id == track.Id, cancellationToken);
                Assert.Equal(mediaUrl, stored.MediaUrl);
                Assert.Equal("video", stored.MediaKind);
                Assert.Equal("ready", stored.CacheStatus);
            }

            const string audioUrl = "/api/SoundRequest/cache/vid00000000/audio.m4a";
            await relay.NotifyCompletedAsync(
                new YouTubeCacheCompletion(
                    "vid00000000",
                    YouTubeMediaKind.Audio,
                    true,
                    audioUrl,
                    null,
                    ReplacesReadyMedia: true
                )
            );

            await using (var verify = await _factory.CreateDbContextAsync(cancellationToken))
            {
                var stored = await verify
                    .Tracks.AsNoTracking()
                    .SingleAsync(item => item.Id == track.Id, cancellationToken);
                Assert.Equal(audioUrl, stored.MediaUrl);
                Assert.Equal("audio", stored.MediaKind);
                Assert.Equal("ready", stored.CacheStatus);
            }

            await relay.NotifyRemovedAsync("vid00000000");

            await using (var verify = await _factory.CreateDbContextAsync(cancellationToken))
            {
                var stored = await verify
                    .Tracks.AsNoTracking()
                    .SingleAsync(item => item.Id == track.Id, cancellationToken);
                Assert.Null(stored.MediaUrl);
                Assert.Null(stored.MediaKind);
                Assert.Equal("none", stored.CacheStatus);
            }
        }
        finally
        {
            await applier.StopAsync(cancellationToken);
        }

        await relay.NotifyRemovedAsync("vid00000000");
    }

    [Fact]
    public async Task FailedYandexMusicCompletionSkipsCurrentTrackAndRemovalResetsFields()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using (var cleanup = await _factory.CreateDbContextAsync(cancellationToken))
        {
            await cleanup.QueueItems.ExecuteDeleteAsync(cancellationToken);
            await cleanup.Tracks.ExecuteDeleteAsync(cancellationToken);
            await cleanup.PlayerStates.ExecuteDeleteAsync(cancellationToken);
        }

        const string cacheKey = "ym-143540328";
        var track = new BaseTrackInfo
        {
            Id = Guid.NewGuid(),
            TrackName = "VIBE COP",
            Url = new Uri("https://music.yandex.ru/album/39688866/track/143540328"),
            VideoId = "yandexmusic:143540328",
            CacheStatus = "queued",
        };
        var queueItem = new QueueItem
        {
            Id = Guid.NewGuid(),
            TrackId = track.Id,
            Track = track,
            QueueOrder = 0,
            RequestedByTwitchId = "viewer",
        };
        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            db.Tracks.Add(track);
            db.QueueItems.Add(queueItem);
            await db.SaveChangesAsync(cancellationToken);
        }

        var queue = new SoundRequestUserQueue(_factory, _lifetime, _stateManager);
        var activity = new Mock<IBusinessActivityLogger>();
        var player = new MainPlayer(
            _stateManager,
            _notifier,
            new TrackEventRelay(),
            queue,
            _factory,
            _lifetime,
            new Mock<IMarsSchemaReady<MediaDbContext>>().Object,
            activity.Object,
            NullLogger<MainPlayer>.Instance
        );
        await _stateManager.StartPlayingAsync(queueItem, notify: false);
        var relay = new YouTubeCacheRelay();
        var applier = new YouTubeCacheStateApplier(
            _factory,
            player,
            _notifier,
            relay,
            activity.Object,
            NullLogger<YouTubeCacheStateApplier>.Instance
        );

        await applier.StartAsync(cancellationToken);
        try
        {
            await relay.NotifyCompletedAsync(
                new YouTubeCacheCompletion(
                    cacheKey,
                    YouTubeMediaKind.Audio,
                    false,
                    null,
                    "smart_preview"
                )
            );

            Assert.Null(player.GetState().CurrentQueueItem);
            activity.Verify(
                logger =>
                    logger.Log(
                        It.Is<BusinessActivity>(item =>
                            item.Action == "playback-skipped" && item.Platform == "YandexMusic"
                        )
                    ),
                Times.Once
            );

            await relay.NotifyRemovedAsync(cacheKey);

            await using var verify = await _factory.CreateDbContextAsync(cancellationToken);
            var stored = await verify
                .Tracks.AsNoTracking()
                .SingleAsync(item => item.Id == track.Id, cancellationToken);
            Assert.Null(stored.MediaUrl);
            Assert.Null(stored.MediaKind);
            Assert.Equal("none", stored.CacheStatus);
        }
        finally
        {
            await applier.StopAsync(cancellationToken);
        }
    }
}
