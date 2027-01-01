using MARS.Platform.Infrastructure.Events;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Shared.Constants.SoundRequest;
using MARS.Shared.Contracts.SoundRequest;
using MARS.Shared.Kernel.Observability;
using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Tests.Grpc;
using MARS.SoundRequest.Tests.Support;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using BaseTrackInfo = MARS.SoundRequest.Domain.Entities.BaseTrackInfo;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// Отчёт, очистка и истечение TTL браузерного трека публикуют состояние только
/// когда SoundRequest пуст; непустой SoundRequest отчёт не показывает.
/// </summary>
public class BrowserTrackBroadcastTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 3, 15, 10, 30, 0, TimeSpan.Zero);

    private readonly TestDbContextFactory _factory = new();
    private readonly TestHostApplicationLifetime _lifetime = new();
    private readonly ManualTimeProvider _time = new(Start);
    private readonly EventBroadcaster<SoundRequestEvent> _broadcaster = new();
    private readonly StateManager _stateManager;
    private readonly SoundRequestUserQueue _queue;
    private readonly BrowserTrackStore _store;
    private readonly BrowserTrackPresentation _presentation;
    private readonly BrowserTrackStateService _stateService;
    private readonly MainPlayer _player;

    public BrowserTrackBroadcastTests()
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
            new SoundRequestNotifier(_broadcaster),
            new TrackEventRelay(),
            _queue,
            _factory,
            _lifetime,
            new Mock<IMarsSchemaReady<MediaDbContext>>().Object,
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<MainPlayer>.Instance,
            null,
            _presentation
        );
    }

    public void Dispose()
    {
        ((IHostedService)_player).StopAsync(CancellationToken.None).GetAwaiter().GetResult();
        _stateManager.Dispose();
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Report_broadcasts_state_with_browser_track_when_empty()
    {
        await StartAsync();
        await MakeEmptyAsync();
        using var subscription = _broadcaster.Subscribe("test");

        Assert.True(await _stateService.ApplyAsync(Report(playing: true)));

        var state = (await ReadStateAsync(subscription)).PlayerStateChange!;
        Assert.NotNull(state.BrowserTrack);
        Assert.Equal("Song", state.BrowserTrack!.Title);
        Assert.Equal(Start.UtcDateTime.ToString("O"), state.BrowserTrack.ReportedAtUtc);
    }

    [Fact]
    public async Task Clear_broadcasts_state_without_browser_track_when_empty()
    {
        await StartAsync();
        await MakeEmptyAsync();
        using var subscription = _broadcaster.Subscribe("test");
        await _stateService.ApplyAsync(Report(playing: true));
        _ = await ReadStateAsync(subscription);

        Assert.True(await _stateService.ApplyAsync(Report(playing: false, title: string.Empty)));

        var state = (await ReadStateAsync(subscription)).PlayerStateChange!;
        Assert.Null(state.BrowserTrack);
    }

    [Fact]
    public async Task Expiry_broadcasts_state_without_browser_track_when_empty()
    {
        await StartAsync();
        await MakeEmptyAsync();
        using var subscription = _broadcaster.Subscribe("test");
        await _stateService.ApplyAsync(Report(playing: true));
        _ = await ReadStateAsync(subscription);

        _time.Advance(TimeSpan.FromSeconds(BrowserTrackConstants.TtlSeconds + 1));

        Assert.True(await _stateService.ExpireIfNeededAsync());
        var state = (await ReadStateAsync(subscription)).PlayerStateChange!;
        Assert.Null(state.BrowserTrack);
    }

    [Fact]
    public async Task Expiry_worker_broadcasts_without_any_request()
    {
        await StartAsync();
        await MakeEmptyAsync();
        using var subscription = _broadcaster.Subscribe("test");
        using var worker = new BrowserTrackExpiryWorker(
            _stateService,
            _time,
            NullLogger<BrowserTrackExpiryWorker>.Instance
        );
        await worker.StartAsync(TestContext.Current.CancellationToken);

        await _stateService.ApplyAsync(Report(playing: true));
        _ = await ReadStateAsync(subscription);

        _time.Advance(TimeSpan.FromSeconds(BrowserTrackConstants.TtlSeconds + 1));

        var state = (await ReadStateAsync(subscription)).PlayerStateChange!;
        Assert.Null(state.BrowserTrack);

        await worker.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Non_empty_sound_request_neither_exposes_nor_broadcasts_report()
    {
        await StartAsync();
        var queued = await _queue.AddToQueueAsync(
            new BaseTrackInfo
            {
                TrackName = "Queued",
                Url = new Uri("https://example.test/queued"),
                VideoId = "queued",
            },
            "viewer",
            DateTime.UtcNow
        );
        await _stateManager.SetPlaybackStateAsync(PlaybackState.Playing, notify: false);
        using var subscription = _broadcaster.Subscribe("test");

        Assert.True(await _stateService.ApplyAsync(Report(playing: true)));

        Assert.False(await WaitForMessageAsync(subscription, TimeSpan.FromMilliseconds(250)));
        var state = await _stateManager.GetStateAsync();
        Assert.Null(_presentation.GetVisible(state));
        Assert.NotNull(_store.GetActive());

        await _queue.RemoveFromQueueAsync(queued.Id);
        await _stateManager.SetPausedAsync(true, notify: true);

        var published = (await ReadStateAsync(subscription)).PlayerStateChange!;
        Assert.NotNull(published.BrowserTrack);
        Assert.Equal("Song", published.BrowserTrack!.Title);
    }

    [Fact]
    public async Task Stale_report_does_not_broadcast()
    {
        await StartAsync();
        await MakeEmptyAsync();
        using var subscription = _broadcaster.Subscribe("test");
        await _stateService.ApplyAsync(Report(playing: true, startedAt: 2000));
        _ = await ReadStateAsync(subscription);

        Assert.False(await _stateService.ApplyAsync(Report(playing: true, startedAt: 1000)));

        Assert.False(await WaitForMessageAsync(subscription, TimeSpan.FromMilliseconds(250)));
    }

    private static BrowserTrackReport Report(
        bool playing,
        string title = "Song",
        long startedAt = 1000
    ) =>
        new()
        {
            Source = BrowserTrackConstants.SourceYouTube,
            Title = title,
            Artist = "Artist",
            PositionSeconds = 10,
            Playing = playing,
            TabId = "tab-1",
            StartedAt = startedAt,
        };

    private async Task MakeEmptyAsync() =>
        await _stateManager.SetPlaybackStateAsync(PlaybackState.Playing, notify: false);

    private async Task StartAsync()
    {
        await _stateManager.InitializeAsync();
        await ((IHostedService)_player).StartAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<SoundRequestEvent> ReadStateAsync(
        EventSubscription<SoundRequestEvent> subscription
    )
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var message = await subscription.Reader.ReadAsync(timeout.Token);
        Assert.Equal(SoundRequestEvent.EventOneofCase.PlayerStateChange, message.EventCase);
        return message;
    }

    private static async Task<bool> WaitForMessageAsync(
        EventSubscription<SoundRequestEvent> subscription,
        TimeSpan timeout
    )
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken
        );
        timeoutSource.CancelAfter(timeout);
        try
        {
            return await subscription.Reader.WaitToReadAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
