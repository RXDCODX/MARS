using MARS.Platform.Infrastructure.Events;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Shared.Contracts.SoundRequest;
using MARS.Shared.Kernel.Observability;
using MARS.SoundRequest.Application.Configuration;
using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Application.YouTubeCache;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Tests.Grpc;
using MARS.TestKit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// Плеер поверх настоящего состояния и настоящей БД в памяти.
///
/// Плеер — самый крупный класс сервиса, и почти всё в нём — переходы состояния:
/// пауза, снятие с паузы, пропуск, конец трека. Проверять их с заглушками
/// бессмысленно: заглушка StateManager ничего не хранит, и тест утверждал бы,
/// что вызов состояние изменил. Состояние и очередь здесь настоящие
/// отключён настройками — с ним не ходим в сеть.
/// </summary>
public class MainPlayerTests : IDisposable
{
    private readonly TestDbContextFactory _factory;
    private readonly TestHostApplicationLifetime _lifetime = new();
    private readonly StateManager _stateManager;
    private readonly SoundRequestUserQueue _queue;
    private readonly MainPlayer _player;
    private readonly Mock<IYouTubeMediaCache> _youTubeCache = new();
    private readonly Mock<IBusinessActivityLogger> _businessActivity = new();
    private readonly Mock<ILogger<MainPlayer>> _logger = new();
    private bool _started;

    public MainPlayerTests()
    {
        _factory = new TestDbContextFactory();
        using (var database = _factory.CreateDbContext())
        {
            database.Database.EnsureCreated();
            database.Tracks.RemoveRange(database.Tracks);
            database.QueueItems.RemoveRange(database.QueueItems);
            database.PlayerStates.RemoveRange(database.PlayerStates);
            database.SaveChanges();
        }

        _youTubeCache
            .Setup(cache =>
                cache.EnsureAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                (string videoId, string url, bool wantVideo, CancellationToken cancellationToken) =>
                    new YouTubeCacheInfo(
                        videoId,
                        "queued",
                        string.Empty,
                        string.Empty,
                        "queued",
                        "queued",
                        null
                    )
            );

        _stateManager = new StateManager(_factory, _lifetime, NullLogger<StateManager>.Instance);
        _queue = new SoundRequestUserQueue(_factory, _lifetime, _stateManager);

        _player = new MainPlayer(
            _stateManager,
            new Mock<SoundRequestNotifier>(new EventBroadcaster<SoundRequestEvent>()).Object,
            new TrackEventRelay(),
            _queue,
            _factory,
            _lifetime,
            new Mock<IMarsSchemaReady<MediaDbContext>>().Object,
            _businessActivity.Object,
            _logger.Object,
            _youTubeCache.Object
        );
    }

    public void Dispose()
    {
        if (_started)
        {
            ((IHostedService)_player).StopAsync(CancellationToken.None).GetAwaiter().GetResult();
        }

        _stateManager.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task StartedPlayerHasDefaultState()
    {
        await using (var cleanup = _factory.CreateDbContext())
        {
            cleanup.PlayerStates.RemoveRange(cleanup.PlayerStates);
            await cleanup.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await StartAsync();

        var state = _player.GetState();

        Assert.Equal(PlaybackState.Stopped, state.State);
        Assert.False(state.IsMuted);
        Assert.Equal(100f, state.Volume);
        Assert.Null(state.CurrentQueueItem);
    }

    [Fact]
    public async Task PlayMovesTrackToCurrentAndPlayingState()
    {
        await StartAsync();
        var queueItem = await AddToQueueAsync("трек-1");

        await _player.PlayAsync(queueItem, TestContext.Current.CancellationToken);

        var state = _player.GetState();
        Assert.Equal(PlaybackState.Playing, state.State);
        Assert.Equal("трек-1", state.CurrentQueueItem!.Track!.TrackName);
        _businessActivity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Action == "track-played"
                        && activity.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task PauseAndResumeToggleState()
    {
        await StartAsync();
        var queueItem = await AddToQueueAsync("трек-1");
        await _player.PlayAsync(queueItem, TestContext.Current.CancellationToken);

        await _player.PauseAsync(TestContext.Current.CancellationToken);
        Assert.Equal(PlaybackState.Paused, _player.GetState().State);

        await _player.ResumeAsync(TestContext.Current.CancellationToken);
        Assert.Equal(PlaybackState.Playing, _player.GetState().State);
    }

    [Fact]
    public async Task StopClearsPlaybackState()
    {
        await StartAsync();
        var queueItem = await AddToQueueAsync("трек-1");
        await _player.PlayAsync(queueItem, TestContext.Current.CancellationToken);

        await _player.StopAsync(TestContext.Current.CancellationToken);

        Assert.Equal(PlaybackState.Stopped, _player.GetState().State);
    }

    /// <summary>
    /// Mute не должен терять громкость: после разглушения трек звучит на прежнем
    /// уровне, а не на нуле.
    /// </summary>
    [Fact]
    public async Task MuteKeepsVolumeForUnmute()
    {
        await StartAsync();
        await _player.SetVolumeAsync(40f, TestContext.Current.CancellationToken);

        await _player.MuteAsync(TestContext.Current.CancellationToken);
        Assert.True(_player.GetState().IsMuted);

        await _player.UnmuteAsync(TestContext.Current.CancellationToken);
        var state = _player.GetState();
        Assert.False(state.IsMuted);
        Assert.Equal(40f, state.Volume);
        _businessActivity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Action == "player-muted"
                        && activity.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
        _businessActivity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Action == "player-unmuted"
                        && activity.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task VolumeIsStoredAsGiven()
    {
        await StartAsync();

        await _player.SetVolumeAsync(77f, TestContext.Current.CancellationToken);

        Assert.Equal(77f, _player.GetState().Volume);
    }

    /// <summary>
    /// Пропуск на пустой очереди переводит плеер в ожидание: иначе на стриме
    /// остался бы трек, которого уже нет.
    /// </summary>
    [Fact]
    public async Task SkipOnEmptyQueueClearsCurrentItem()
    {
        await StartAsync();

        await _player.SkipAsync(TestContext.Current.CancellationToken);

        Assert.Null(_player.GetState().CurrentQueueItem);
    }

    /// <summary>
    /// «Играть» запускает текущий трек, а не продвигает очередь.
    ///
    /// Иначе только что добавленный трек (он единственный, с порядком 0)
    /// сдвигался в историю и не воспроизводился вовсе: на стриме нажатие на
    /// play не давало звука, а трек молча уходил в проигранные.
    /// </summary>
    [Fact]
    public async Task PlayingStartsThePendingTrackInsteadOfSkippingIt()
    {
        await StartAsync();
        await AddToQueueAsync("трек-1");

        await _player.PlayAsync();

        var state = _player.GetState();
        Assert.Equal(PlaybackState.Playing, state.State);
        Assert.Equal("трек-1", state.CurrentQueueItem?.Track?.TrackName);
    }

    /// <summary>
    /// Уже загруженный текущий трек «играть» запускает, а не перематывает
    /// очередь дальше: иначе play на паузе проглатывал бы трек.
    /// </summary>
    [Fact]
    public async Task PlayingResumesFromTheCurrentTrack()
    {
        await StartAsync();
        var queueItem = await AddToQueueAsync("трек-1");
        await AddToQueueAsync("трек-2");
        await _player.EnsureCurrentQueueItemLoadedAsync();

        await _player.PlayAsync();

        Assert.Equal("трек-1", _player.GetState().CurrentQueueItem?.Track?.TrackName);
        Assert.Equal(queueItem.Id, _player.GetState().CurrentQueueItem?.Id);
    }

    /// <summary>
    /// На паузе «играть» снимает паузу, а не начинает следующий трек.
    /// </summary>
    [Fact]
    public async Task PlayingWhilePausedResumesSameTrack()
    {
        await StartAsync();
        var queueItem = await AddToQueueAsync("трек-1");
        await _player.PlayAsync(queueItem, TestContext.Current.CancellationToken);
        await _player.PauseAsync(TestContext.Current.CancellationToken);

        await _player.PlayAsync();

        Assert.Equal(PlaybackState.Playing, _player.GetState().State);
        Assert.Equal(queueItem.Id, _player.GetState().CurrentQueueItem?.Id);
    }

    [Fact]
    public async Task TogglePlayPauseFollowsState()
    {
        await StartAsync();
        var queueItem = await AddToQueueAsync("трек-1");
        await _player.PlayAsync(queueItem, TestContext.Current.CancellationToken);

        await _player.TogglePlayPauseAsync();
        Assert.Equal(PlaybackState.Paused, _player.GetState().State);

        await _player.TogglePlayPauseAsync();
        Assert.Equal(PlaybackState.Playing, _player.GetState().State);
    }

    /// <summary>
    /// Конец последнего трека в очереди очищает текущий: иначе плеер навсегда
    /// остался бы на уже закончившемся треке.
    /// </summary>
    [Fact]
    public async Task TrackEndedOnLastItemClearsCurrent()
    {
        await StartAsync();
        var queueItem = await AddToQueueAsync("трек-1");
        await _player.PlayAsync(queueItem, TestContext.Current.CancellationToken);

        await _player.OnTrackEndedAsync(queueItem.Track!);

        Assert.Null(_player.GetState().CurrentQueueItem);
    }

    [Fact]
    public async Task TrackEndedOfForeignTrackChangesNothing()
    {
        await StartAsync();
        var queueItem = await AddToQueueAsync("трек-1");
        await _player.PlayAsync(queueItem, TestContext.Current.CancellationToken);

        await _player.OnTrackEndedAsync(Track("чужой"));

        Assert.Equal(queueItem.Id, _player.GetState().CurrentQueueItem?.Id);
    }

    [Fact]
    public async Task TrackStartedOnlyNotifiesSubscribers()
    {
        await StartAsync();
        var queueItem = await AddToQueueAsync("трек-1");

        await _player.OnTrackStartedAsync(queueItem.Track!);

        Assert.Equal(PlaybackState.Stopped, _player.GetState().State);
    }

    [Fact]
    public async Task TrackErrorOnLastTrackClearsCurrentItem()
    {
        await StartAsync();
        var queueItem = await AddToQueueAsync("трек-1");
        await _player.PlayAsync(queueItem, TestContext.Current.CancellationToken);

        await _player.OnTrackErrorAsync(queueItem.Track!);

        var state = _player.GetState();
        Assert.Null(state.CurrentQueueItem);
        Assert.Null(state.CurrentQueueItemId);
        Assert.Equal(PlaybackState.WaitingForTrack, state.State);
    }

    [Fact]
    public async Task QueueIsReturnedAndItemsAreRemovable()
    {
        await StartAsync();
        var queueItem = await AddToQueueAsync("трек-1");

        Assert.Single(await _player.GetQueueAsync());

        await _player.RemoveQueueItemAsync(queueItem.Id);

        Assert.Empty(await _player.GetQueueAsync());
    }

    [Fact]
    public async Task HistoryIsFilledAfterSkip()
    {
        await StartAsync();
        Assert.Empty(await _player.GetHistoryAsync());
        Assert.Empty(await _player.GetHistoryQueueItemsAsync());

        var queueItem = await AddToQueueAsync("трек-1");
        await _player.PlayAsync(queueItem, TestContext.Current.CancellationToken);
        await _player.SkipAsync(TestContext.Current.CancellationToken);

        Assert.NotEmpty(await _player.GetHistoryAsync());
        _businessActivity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Action == "track-skipped"
                        && activity.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task PreviousFromHistoryIsPlayedBack()
    {
        await StartAsync();
        var queueItem = await AddToQueueAsync("трек-1");
        await _player.PlayAsync(queueItem, TestContext.Current.CancellationToken);
        await _player.SkipAsync(TestContext.Current.CancellationToken);

        await _player.PlayPreviousFromHistoryAsync();

        Assert.Equal(PlaybackState.Playing, _player.GetState().State);
        _businessActivity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Action == "track-previous"
                        && activity.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task PreviousFromHistoryUsesNewestHistoryAndNormalizesOrder()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await StartAsync();
        var current = await AddToQueueAsync("текущий");
        var newestHistory = await AddToQueueAsync("свежий");
        var olderHistory = await AddToQueueAsync("старый");

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            var items = await db.QueueItems.ToListAsync(cancellationToken);
            items.Single(item => item.Id == current.Id).QueueOrder = 0;
            items.Single(item => item.Id == newestHistory.Id).QueueOrder = -7;
            items.Single(item => item.Id == olderHistory.Id).QueueOrder = -8;
            await db.SaveChangesAsync(cancellationToken);
        }

        await _player.PlayPreviousFromHistoryAsync();

        Assert.Equal("свежий", _player.GetState().CurrentQueueItem?.Track?.TrackName);

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            var orders = await db
                .QueueItems.AsNoTracking()
                .ToDictionaryAsync(item => item.Id, item => item.QueueOrder, cancellationToken);

            Assert.Equal(0, orders[newestHistory.Id]);
            Assert.Equal(1, orders[current.Id]);
            Assert.Equal(-1, orders[olderHistory.Id]);
        }

        await _player.PlayPreviousFromHistoryAsync();

        Assert.Equal("старый", _player.GetState().CurrentQueueItem?.Track?.TrackName);

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            var orders = await db
                .QueueItems.AsNoTracking()
                .ToDictionaryAsync(item => item.Id, item => item.QueueOrder, cancellationToken);

            Assert.Equal(0, orders[olderHistory.Id]);
            Assert.Equal(1, orders[newestHistory.Id]);
            Assert.Equal(2, orders[current.Id]);
        }
    }

    [Fact]
    public async Task PreviousFromEmptyHistoryKeepsState()
    {
        await StartAsync();

        await _player.PlayPreviousFromHistoryAsync();

        Assert.Null(_player.GetState().CurrentQueueItem);
    }

    [Fact]
    public async Task PlayingByIdTakesItemFromQueue()
    {
        await StartAsync();
        await AddToQueueAsync("трек-1");
        var second = await AddToQueueAsync("трек-2");

        await _player.PlayQueueItemAsync(second.Id);

        Assert.Equal("трек-2", _player.GetState().CurrentQueueItem?.Track?.TrackName);
    }

    [Fact]
    public async Task PlayingByUnknownIdChangesNothing()
    {
        await StartAsync();

        await _player.PlayQueueItemAsync(Guid.NewGuid());

        Assert.Null(_player.GetState().CurrentQueueItem);
    }

    [Fact]
    public async Task EnsureCurrentQueueItemIsLoadedFromQueue()
    {
        await StartAsync();
        var queueItem = await AddToQueueAsync("трек-1");

        await _player.EnsureCurrentQueueItemLoadedAsync();

        Assert.Equal(queueItem.Id, _player.GetState().CurrentQueueItem?.Id);
    }

    [Fact]
    public async Task VideoDisplayIsStoredInState()
    {
        await StartAsync();

        await _player.SetVideoDisplayAsync(
            VideoDisplay.AudioOnly,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(VideoDisplay.AudioOnly, _player.GetState().VideoState);
    }

    /// <summary>
    /// После рестарта MediaStorage в БД остаётся старый mediaUrl, а RAM-кеша нет.
    /// Старт обязан сверить кеш и снять мёртвую ссылку до публикации состояния,
    /// иначе плеер получит 404 и молча пропустит трек.
    /// </summary>
    [Fact]
    public async Task PlayRefreshesYouTubeCacheAndDropsStaleMediaUrl()
    {
        await StartAsync();
        const string videoId = "dQw4w9WgXcQ";
        var queueItem = await AddToQueueAsync(
            new BaseTrackInfo
            {
                TrackName = "Кешированный трек",
                Url = new Uri($"https://www.youtube.com/watch?v={videoId}"),
                VideoId = videoId,
                MediaUrl = $"/api/SoundRequest/cache/{videoId}/audio.m4a",
                MediaKind = "audio",
                CacheStatus = "ready",
            }
        );
        _youTubeCache
            .Setup(cache =>
                cache.EnsureAsync(
                    videoId,
                    It.IsAny<string>(),
                    It.IsAny<bool>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new YouTubeCacheInfo(
                    videoId,
                    "queued",
                    string.Empty,
                    string.Empty,
                    "queued",
                    "queued",
                    null
                )
            );

        await _player.PlayAsync(queueItem, TestContext.Current.CancellationToken);

        var currentTrack = _player.GetState().CurrentQueueItem!.Track!;
        Assert.Null(currentTrack.MediaUrl);
        Assert.Equal("queued", currentTrack.CacheStatus);
        Assert.Equal("video", currentTrack.MediaKind);

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var stored = await db
            .Tracks.AsNoTracking()
            .SingleAsync(track => track.VideoId == videoId, TestContext.Current.CancellationToken);
        Assert.Null(stored.MediaUrl);
        Assert.Equal("queued", stored.CacheStatus);
    }

    /// <summary>
    /// Событие Started приходит уже после старта. Ответ Ensure queued не должен
    /// понижать готовый кеш: иначе прогретый трек на секунду потерял бы URL.
    /// </summary>
    [Fact]
    public async Task WarmDoesNotDowngradeReadyCache()
    {
        await StartAsync();
        const string videoId = "dQw4w9WgXcQ";
        const string readyUrl = "/api/SoundRequest/cache/dQw4w9WgXcQ/audio.m4a";
        var queueItem = await AddToQueueAsync(
            new BaseTrackInfo
            {
                TrackName = "Готовый трек",
                Url = new Uri($"https://www.youtube.com/watch?v={videoId}"),
                VideoId = videoId,
                MediaUrl = readyUrl,
                MediaKind = "audio",
                CacheStatus = "ready",
            }
        );

        var warm = typeof(MainPlayer).GetMethod(
            "WarmYouTubeCacheAsync",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
        )!;
        await (Task)warm.Invoke(_player, [queueItem.Track!])!;

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var stored = await db
            .Tracks.AsNoTracking()
            .SingleAsync(track => track.VideoId == videoId, TestContext.Current.CancellationToken);

        Assert.Equal(readyUrl, stored.MediaUrl);
        Assert.Equal("ready", stored.CacheStatus);
        Assert.Equal("audio", stored.MediaKind);
    }

    /// <summary>
    /// ErrorPlaying для YouTube-трека — сигнал внутреннего бага управления
    /// воспроизведением: пишется Critical, затем скип идёт прежним путём.
    /// </summary>
    [Fact]
    public async Task YouTubeErrorPlayingIsLoggedAsCritical()
    {
        var track = new BaseTrackInfo
        {
            TrackName = "YouTube трек",
            Url = new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"),
            VideoId = "dQw4w9WgXcQ",
        };
        var method = typeof(MainPlayer).GetMethod(
            "TrackEventRelayOnError",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
        )!;

        await (Task)method.Invoke(_player, [track])!;

        _logger.Verify(
            logger =>
                logger.Log(
                    LogLevel.Critical,
                    It.IsAny<EventId>(),
                    It.IsAny<It.IsAnyType>(),
                    It.IsAny<Exception?>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task PlayFromStoppedWithEmptyQueueWaitsForTrack()
    {
        await StartAsync();

        await _player.PlayAsync();

        var state = _player.GetState();
        Assert.Equal(PlaybackState.WaitingForTrack, state.State);
        Assert.Null(state.CurrentQueueItem);
        Assert.Null(state.CurrentQueueItemId);
    }

    [Fact]
    public async Task TogglePlayPauseFromStoppedWithQueuePauses()
    {
        await StartAsync();
        await AddToQueueAsync("трек-1");

        await _player.TogglePlayPauseAsync();

        Assert.Equal(PlaybackState.Paused, _player.GetState().State);
    }

    [Fact]
    public async Task TrackErrorWithNextTracksPlaysNext()
    {
        var seeded = await SeedQueueAsync([("History", -1), ("Current", 0), ("Next", 1)]);
        await StartAsync();
        await _player.EnsureCurrentQueueItemLoadedAsync();
        await _stateManager.SetPlaybackStateAsync(PlaybackState.Playing, notify: false);

        await _player.OnTrackErrorAsync(seeded["Current"].Track!);

        var state = await _stateManager.GetStateAsync();
        Assert.Equal("Next", state.CurrentQueueItem?.Track?.TrackName);
    }

    [Fact]
    public async Task SkipPlaysNextTrack()
    {
        await StartAsync();
        var first = await AddToQueueAsync("трек-1");
        await AddToQueueAsync("трек-2");
        await _player.PlayAsync(first, TestContext.Current.CancellationToken);

        await _player.SkipAsync(TestContext.Current.CancellationToken);

        var state = _player.GetState();
        Assert.Equal(PlaybackState.Playing, state.State);
        Assert.Equal("трек-2", state.CurrentQueueItem?.Track?.TrackName);
    }

    [Fact]
    public async Task SkipWithoutCurrentPlaysNextOrderedItem()
    {
        await StartAsync();
        await AddToQueueAsync("трек-1");
        await AddToQueueAsync("трек-2");

        await _player.SkipAsync(TestContext.Current.CancellationToken);

        var state = _player.GetState();
        Assert.Equal(PlaybackState.Playing, state.State);
        Assert.Equal("трек-2", state.CurrentQueueItem?.Track?.TrackName);
    }

    [Fact]
    public async Task PlayNextFromEmptyQueueWaitsForTrack()
    {
        await StartAsync();

        await _player.PlayNextFromQueueAsync();

        var state = _player.GetState();
        Assert.Equal(PlaybackState.WaitingForTrack, state.State);
        Assert.Null(state.CurrentQueueItem);
    }

    [Fact]
    public async Task EnsureCurrentQueueItemLoadedTwiceChangesNothing()
    {
        await StartAsync();
        await AddToQueueAsync("трек-1");
        await _player.EnsureCurrentQueueItemLoadedAsync();
        var loadedId = _player.GetState().CurrentQueueItemId;

        await _player.EnsureCurrentQueueItemLoadedAsync();

        var state = _player.GetState();
        Assert.Equal(loadedId, state.CurrentQueueItemId);
        Assert.Equal("трек-1", state.CurrentQueueItem?.Track?.TrackName);
    }

    [Fact]
    public async Task HostedServiceStopDoesNotThrow()
    {
        await StartAsync();

        await ((IHostedService)_player).StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task StartLoadsSeededCurrentTrackByOrderZero()
    {
        await SeedQueueAsync([("History", -1), ("Current", 0), ("Next", 1)]);
        await StartAsync();

        await _player.EnsureCurrentQueueItemLoadedAsync();

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var dbCurrent = await db
            .QueueItems.AsNoTracking()
            .Include(item => item.Track)
            .SingleAsync(item => item.QueueOrder == 0, TestContext.Current.CancellationToken);
        var state = await _stateManager.GetStateAsync();
        Assert.Equal(dbCurrent.Id, state.CurrentQueueItemId);
        Assert.Equal("Current", state.CurrentQueueItem?.Track?.TrackName);
        Assert.Equal("Current", dbCurrent.Track?.TrackName);
    }

    [Fact]
    public async Task PlayPreviousFromHistoryMovesItToCurrentAndShiftsForward()
    {
        var seeded = await SeedQueueAsync([("History", -1), ("Current", 0), ("Next", 1)]);
        await StartAsync();
        await _player.EnsureCurrentQueueItemLoadedAsync();

        await _player.PlayPreviousFromHistoryAsync();

        var state = await _stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.Playing, state.State);
        Assert.Equal("History", state.CurrentQueueItem?.Track?.TrackName);

        var orders = await ReadOrdersAsync();
        Assert.Equal(0, orders[seeded["History"].Id]);
        Assert.Equal(1, orders[seeded["Current"].Id]);
        Assert.Equal(2, orders[seeded["Next"].Id]);
    }

    [Fact]
    public async Task PlayPreviousThenPlayNextReturnsToPreviousTrack()
    {
        var seeded = await SeedQueueAsync([("History", -1), ("Current", 0), ("Next", 1)]);
        await StartAsync();
        await _player.EnsureCurrentQueueItemLoadedAsync();

        await _player.PlayPreviousFromHistoryAsync();
        await _player.PlayNextFromQueueAsync();

        var state = await _stateManager.GetStateAsync();
        Assert.Equal("Current", state.CurrentQueueItem?.Track?.TrackName);

        var orders = await ReadOrdersAsync();
        Assert.Equal(-1, orders[seeded["History"].Id]);
        Assert.Equal(0, orders[seeded["Current"].Id]);
        Assert.Equal(1, orders[seeded["Next"].Id]);
    }

    [Fact]
    public async Task PlayHistoryItemKeepsForwardNavigation()
    {
        var seeded = await SeedQueueAsync([("History", -1), ("Current", 0), ("Next", 1)]);
        await StartAsync();

        await _player.PlayQueueItemAsync(seeded["History"].Id);
        await _player.PlayNextFromQueueAsync();

        var state = await _stateManager.GetStateAsync();
        Assert.Equal("Current", state.CurrentQueueItem?.Track?.TrackName);
    }

    [Fact]
    public async Task EnsureCurrentQueueItemLoadedPersistsCurrentInDatabase()
    {
        await SeedQueueAsync([("History", -1), ("Current", 0), ("Next", 1)]);
        await StartAsync();

        await _player.EnsureCurrentQueueItemLoadedAsync();

        var state = await _stateManager.GetStateAsync();
        Assert.Equal("Current", state.CurrentQueueItem?.Track?.TrackName);
        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var dbState = await db
            .PlayerStates.AsNoTracking()
            .SingleAsync(TestContext.Current.CancellationToken);
        var orderZeroId = await db
            .QueueItems.AsNoTracking()
            .Where(item => item.QueueOrder == 0)
            .Select(item => item.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(orderZeroId, dbState.CurrentQueueItemId);
        Assert.Equal(orderZeroId, state.CurrentQueueItemId);
    }

    [Fact]
    public async Task HistoryReturnsLatestTracksInDescendingOrderWithLimit()
    {
        await SeedQueueAsync([("Oldest", -3), ("Middle", -2), ("Latest", -1), ("Current", 0)]);
        await StartAsync();

        var history = await _player.GetHistoryAsync(2);
        var historyQueue = await _player.GetHistoryQueueItemsAsync(2);

        Assert.Equal(2, history.Count);
        Assert.Equal("Latest", history[0].TrackName);
        Assert.Equal("Middle", history[1].TrackName);
        Assert.Equal(2, historyQueue.Count);
        Assert.Equal(-1, historyQueue[0].QueueOrder);
        Assert.Equal(-2, historyQueue[1].QueueOrder);
    }

    [Fact]
    public async Task PlayPreviousWithoutHistoryChangesNothing()
    {
        var seeded = await SeedQueueAsync([("Current", 0), ("Next", 1)]);
        await StartAsync();
        await _player.EnsureCurrentQueueItemLoadedAsync();

        await _player.PlayPreviousFromHistoryAsync();

        var state = await _stateManager.GetStateAsync();
        Assert.Equal("Current", state.CurrentQueueItem?.Track?.TrackName);
        var orders = await ReadOrdersAsync();
        Assert.Equal(0, orders[seeded["Current"].Id]);
        Assert.Equal(1, orders[seeded["Next"].Id]);
    }

    [Fact]
    public async Task PlayPreviousThenForwardTwiceMovesHistoryBackwardAndQueueForward()
    {
        var seeded = await SeedQueueAsync([
            ("History2", -2),
            ("History1", -1),
            ("Current", 0),
            ("Next1", 1),
            ("Next2", 2),
        ]);
        await StartAsync();

        await _player.PlayPreviousFromHistoryAsync();
        await _player.PlayNextFromQueueAsync();
        await _player.PlayNextFromQueueAsync();

        var state = await _stateManager.GetStateAsync();
        Assert.Equal("Next1", state.CurrentQueueItem?.Track?.TrackName);

        var orders = await ReadOrdersAsync();
        Assert.Equal(-3, orders[seeded["History2"].Id]);
        Assert.Equal(-2, orders[seeded["History1"].Id]);
        Assert.Equal(-1, orders[seeded["Current"].Id]);
        Assert.Equal(0, orders[seeded["Next1"].Id]);
        Assert.Equal(1, orders[seeded["Next2"].Id]);
    }

    [Fact]
    public async Task PlayNextTrimsHistoryToLatestThousand()
    {
        var entries = new List<(string Name, int Order)>();
        for (var i = 0; i < 1002; i++)
        {
            entries.Add(($"History-{i}", -(1002 - i)));
        }

        entries.Add(("Current", 0));
        entries.Add(("Next", 1));
        await SeedQueueAsync(entries);
        await StartAsync();

        await _player.PlayNextFromQueueAsync();

        var state = await _stateManager.GetStateAsync();
        Assert.Equal("Next", state.CurrentQueueItem?.Track?.TrackName);
        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var history = await db
            .QueueItems.AsNoTracking()
            .Include(item => item.Track)
            .Where(item => item.QueueOrder < 0)
            .Select(item => item.Track!.TrackName)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1000, history.Count);
        Assert.DoesNotContain("History-0", history);
        Assert.DoesNotContain("History-1", history);
        Assert.DoesNotContain("History-2", history);
        Assert.Contains("Current", history);
    }

    [Fact]
    public async Task PlayNextFromQueueKeepsStateAndOrderZeroInSync()
    {
        var seeded = await SeedQueueAsync([("History", -1), ("Current", 0), ("Next", 1)]);
        await StartAsync();

        await _player.PlayNextFromQueueAsync();

        var state = await _stateManager.GetStateAsync();
        Assert.NotNull(state.CurrentQueueItem);
        Assert.NotNull(state.CurrentQueueItemId);
        Assert.Equal(state.CurrentQueueItem!.Id, state.CurrentQueueItemId);
        Assert.Equal("Next", state.CurrentQueueItem.Track!.TrackName);

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var queueItems = await db
            .QueueItems.AsNoTracking()
            .Include(item => item.Track)
            .ToListAsync(TestContext.Current.CancellationToken);
        var orderZero = queueItems.Single(item => item.QueueOrder == 0);
        Assert.Equal("Next", orderZero.Track?.TrackName);
        Assert.Equal(state.CurrentQueueItemId, orderZero.Id);
        Assert.Equal(seeded["Next"].Id, orderZero.Id);
        Assert.Single(queueItems, item => item.QueueOrder == 0);
    }

    [Fact]
    public async Task TrackEndedOnCurrentTrackKeepsStateAndOrderZeroInSync()
    {
        await SeedQueueAsync([("History", -1), ("Current", 0), ("Next", 1)]);
        await StartAsync();
        await _player.EnsureCurrentQueueItemLoadedAsync();
        var currentTrack = (await _stateManager.GetStateAsync()).CurrentQueueItem!.Track!;
        await _stateManager.SetPlaybackStateAsync(PlaybackState.Playing, notify: false);

        await _player.OnTrackEndedAsync(currentTrack);

        var state = await _stateManager.GetStateAsync();
        Assert.NotNull(state.CurrentQueueItem);
        Assert.NotNull(state.CurrentQueueItemId);
        Assert.Equal(state.CurrentQueueItem!.Id, state.CurrentQueueItemId);
        Assert.Equal("Next", state.CurrentQueueItem.Track!.TrackName);

        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        var queueItems = await db
            .QueueItems.AsNoTracking()
            .Include(item => item.Track)
            .ToListAsync(TestContext.Current.CancellationToken);
        var orderZero = queueItems.Single(item => item.QueueOrder == 0);
        Assert.Equal("Next", orderZero.Track?.TrackName);
        Assert.Equal(state.CurrentQueueItemId, orderZero.Id);
        Assert.Single(queueItems, item => item.QueueOrder == 0);
    }

    [Fact]
    public async Task WaitingForTrackPlaysNewlyOrderedTrack()
    {
        await StartAsync();
        await _stateManager.SetCurrentQueueItemAsync(null, notify: false);
        Assert.Equal(PlaybackState.WaitingForTrack, _player.GetState().State);
        await SeedQueueAsync([("NewTrack", 1)]);

        await _player.PlayNextFromQueueAsync();

        var state = await _stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.Playing, state.State);
        Assert.Equal("NewTrack", state.CurrentQueueItem?.Track?.TrackName);
    }

    [Fact]
    public async Task TrackEndedOnLastTrackWaitsThenPlaysNewTrack()
    {
        await SeedQueueAsync([("History", -1), ("Current", 0)]);
        await StartAsync();
        await _player.EnsureCurrentQueueItemLoadedAsync();
        var currentTrack = (await _stateManager.GetStateAsync()).CurrentQueueItem!.Track!;
        await _stateManager.SetPlaybackStateAsync(PlaybackState.Playing, notify: false);

        await _player.OnTrackEndedAsync(currentTrack);

        var endedState = await _stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.WaitingForTrack, endedState.State);
        Assert.Null(endedState.CurrentQueueItem);
        await SeedQueueAsync([("NewTrack", 1)]);

        await _player.PlayNextFromQueueAsync();

        var finalState = await _stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.Playing, finalState.State);
        Assert.Equal("NewTrack", finalState.CurrentQueueItem?.Track?.TrackName);
    }

    [Fact]
    public async Task TrackEndedOnLastTrackMovesItToHistoryAndWaits()
    {
        var seeded = await SeedQueueAsync([("History", -1), ("Current", 0)]);
        await StartAsync();
        await _player.EnsureCurrentQueueItemLoadedAsync();
        var currentTrack = (await _stateManager.GetStateAsync()).CurrentQueueItem!.Track!;
        await _stateManager.SetPlaybackStateAsync(PlaybackState.Playing, notify: false);

        await _player.OnTrackEndedAsync(currentTrack);

        var state = await _stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.WaitingForTrack, state.State);
        Assert.Null(state.CurrentQueueItem);
        Assert.Null(state.CurrentQueueItemId);
        var orders = await ReadOrdersAsync();
        Assert.Equal(-1, orders[seeded["Current"].Id]);
        Assert.Equal(2, (await _player.GetHistoryAsync()).Count);
    }

    /// <summary>
    /// Url и VideoId уникальны на каждый трек: очередь ищет существующий трек по
    /// VideoId или Url и обновляет его, а не добавляет новый — с одинаковыми
    /// ссылками два трека слились бы в один.
    /// </summary>
    private static BaseTrackInfo Track(string name) =>
        new()
        {
            TrackName = name,
            Url = new Uri($"https://mars.example.org/{name}"),
            VideoId = Guid.NewGuid().ToString("N"),
        };

    private async Task<QueueItem> AddToQueueAsync(string name) =>
        await _queue.AddToQueueAsync(Track(name), "viewer", DateTime.UtcNow);

    private async Task<QueueItem> AddToQueueAsync(BaseTrackInfo track) =>
        await _queue.AddToQueueAsync(track, "viewer", DateTime.UtcNow);

    private async Task<Dictionary<string, QueueItem>> SeedQueueAsync(
        IEnumerable<(string Name, int Order)> entries
    )
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var result = new Dictionary<string, QueueItem>();
        foreach (var (name, order) in entries)
        {
            var track = Track(name);
            track.Id = Guid.NewGuid();
            var item = new QueueItem
            {
                Id = Guid.NewGuid(),
                TrackId = track.Id,
                Track = track,
                QueueOrder = order,
                RequestedByTwitchId = "viewer",
                RequestedAt = DateTime.UtcNow,
            };
            db.Tracks.Add(track);
            db.QueueItems.Add(item);
            result[name] = item;
        }

        await db.SaveChangesAsync(cancellationToken);
        return result;
    }

    private async Task<Dictionary<Guid, int>> ReadOrdersAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        return await db
            .QueueItems.AsNoTracking()
            .ToDictionaryAsync(item => item.Id, item => item.QueueOrder, cancellationToken);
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
