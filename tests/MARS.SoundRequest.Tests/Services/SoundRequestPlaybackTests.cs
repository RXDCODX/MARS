using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Application.Ports;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Tests.Grpc;
using MARS.TestKit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// Фактический прогресс от оверлея обновляет состояние всегда, но рассылается
/// подписчикам с троттлингом, чтобы не греть пульт на каждом отчёте.
/// </summary>
public class SoundRequestPlaybackTests : IDisposable
{
    private readonly TestDbContextFactory _factory = new();
    private readonly TestHostApplicationLifetime _lifetime = new();
    private readonly StateManager _stateManager;

    public SoundRequestPlaybackTests()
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
    }

    public void Dispose()
    {
        _stateManager.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Track_progress_is_persisted_and_broadcast_throttled()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await _stateManager.InitializeAsync();

        var queue = new SoundRequestUserQueue(_factory, _lifetime, _stateManager);
        var queueItem = await queue.AddToQueueAsync(
            new BaseTrackInfo
            {
                TrackName = "Трек",
                Url = new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"),
                VideoId = "dQw4w9WgXcQ",
                Duration = TimeSpan.FromMinutes(3),
            },
            "viewer",
            DateTime.UtcNow
        );
        await _stateManager.StartPlayingAsync(queueItem, notify: false);

        var broadcasted = new List<PlayerState>();
        _stateManager.StateChanged += (state, _) =>
        {
            broadcasted.Add(state);
            return Task.CompletedTask;
        };

        var playback = new SoundRequestPlayback(
            _stateManager,
            Mock.Of<IPlayerController>(),
            new TrackEventRelay()
        );

        await playback.TrackProgressAsync(10, null, cancellationToken);
        Assert.Single(broadcasted);
        Assert.Equal(TimeSpan.FromSeconds(10), broadcasted[0].CurrentTrackProgress);

        await playback.TrackProgressAsync(11, null, cancellationToken);
        Assert.Single(broadcasted);
        Assert.Equal(
            TimeSpan.FromSeconds(11),
            (await _stateManager.GetStateAsync()).CurrentTrackProgress
        );

        await Task.Delay(1100, cancellationToken);
        await playback.TrackProgressAsync(12, null, cancellationToken);
        Assert.Equal(2, broadcasted.Count);
        Assert.Equal(TimeSpan.FromSeconds(12), broadcasted[1].CurrentTrackProgress);
    }

    [Fact]
    public async Task Front_state_change_does_not_rewrite_progress_or_seek_revision()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await _stateManager.InitializeAsync();
        var queueItem = await AddQueueItemAsync(cancellationToken);
        await _stateManager.StartPlayingAsync(queueItem, notify: false);
        await _stateManager.UpdateCurrentTrackProgressAsync(
            TimeSpan.FromSeconds(42),
            notify: false
        );
        var before = await _stateManager.GetStateAsync();

        var playback = CreatePlayback();
        await playback.FrontStateChangeAsync(
            new PlayerStateHubDto
            {
                State = PlayerStateStateEnum.Paused,
                VideoState = PlayerStateVideoStateEnum.NoVideo,
                IsMuted = true,
                Volume = 35,
                CurrentTrackProgress = "00:00:05",
                SeekRevision = 999,
            },
            cancellationToken
        );

        var after = await _stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.Paused, after.State);
        Assert.Equal(VideoDisplay.NoVideo, after.VideoState);
        Assert.True(after.IsMuted);
        Assert.Equal(35, after.Volume);
        Assert.Equal(TimeSpan.FromSeconds(42), after.CurrentTrackProgress);
        Assert.Equal(before.SeekRevision, after.SeekRevision);
        Assert.Equal(before.VolumeRevision + 1, after.VolumeRevision);
    }

    [Fact]
    public async Task Front_state_change_to_stopped_keeps_current_track_and_progress()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await _stateManager.InitializeAsync();
        var queueItem = await AddQueueItemAsync(cancellationToken);
        await _stateManager.StartPlayingAsync(queueItem, notify: false);
        await _stateManager.UpdateCurrentTrackProgressAsync(
            TimeSpan.FromSeconds(42),
            notify: false
        );
        var before = await _stateManager.GetStateAsync();

        await CreatePlayback()
            .FrontStateChangeAsync(
                new PlayerStateHubDto
                {
                    State = PlayerStateStateEnum.Stopped,
                    VideoState = PlayerStateVideoStateEnum.NoVideo,
                    IsMuted = true,
                    Volume = 35,
                    CurrentTrackProgress = "00:00:05",
                    SeekRevision = 999,
                },
                cancellationToken
            );

        var after = await _stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.Stopped, after.State);
        Assert.Equal(queueItem.Id, after.CurrentQueueItemId);
        Assert.NotNull(after.CurrentQueueItem);
        Assert.Equal(queueItem.Id, after.CurrentQueueItem!.Id);
        Assert.Equal(TimeSpan.FromSeconds(42), after.CurrentTrackProgress);
        Assert.Equal(before.SeekRevision, after.SeekRevision);
        Assert.Equal(VideoDisplay.NoVideo, after.VideoState);
        Assert.True(after.IsMuted);
        Assert.Equal(35, after.Volume);
    }

    [Fact]
    public async Task Repeated_stopped_front_state_change_does_not_toggle_playback_or_queue()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await _stateManager.InitializeAsync();
        var queueItem = await AddQueueItemAsync(cancellationToken);
        await _stateManager.StartPlayingAsync(queueItem, notify: false);
        var playback = CreatePlayback();
        var stoppedState = new PlayerStateHubDto
        {
            State = PlayerStateStateEnum.Stopped,
            VideoState = PlayerStateVideoStateEnum.Video,
            IsMuted = false,
            Volume = 100,
        };

        await playback.FrontStateChangeAsync(stoppedState, cancellationToken);
        var first = await _stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.Stopped, first.State);

        await playback.FrontStateChangeAsync(stoppedState, cancellationToken);
        var second = await _stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.Stopped, second.State);
        Assert.Equal(queueItem.Id, second.CurrentQueueItemId);
        Assert.NotNull(second.CurrentQueueItem);
        Assert.Equal(queueItem.Id, second.CurrentQueueItem!.Id);
    }

    [Fact]
    public async Task Set_volume_returns_applied_volume_and_bumps_revision_only_on_change()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await _stateManager.InitializeAsync();
        var playback = CreatePlayback();
        var initial = await _stateManager.GetStateAsync();

        var first = await playback.SetVolumeAsync(42.5f, cancellationToken);
        Assert.Equal(42.5f, first.Volume);
        Assert.Equal(initial.VolumeRevision + 1, first.VolumeRevision);

        var same = await playback.SetVolumeAsync(42.5f, cancellationToken);
        Assert.Equal(first.VolumeRevision, same.VolumeRevision);

        var clamped = await playback.SetVolumeAsync(150f, cancellationToken);
        Assert.Equal(100f, clamped.Volume);
        Assert.Equal(first.VolumeRevision + 1, clamped.VolumeRevision);
        Assert.Equal(clamped.VolumeRevision, (await _stateManager.GetStateAsync()).VolumeRevision);
    }

    [Fact]
    public async Task Set_volume_is_persisted_after_debounce()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await _stateManager.InitializeAsync();
        var playback = CreatePlayback();

        var result = await playback.SetVolumeAsync(63f, cancellationToken);

        Assert.Equal(63f, (await _stateManager.GetStateAsync()).Volume);
        var deadline = DateTime.UtcNow.AddSeconds(3);
        float storedVolume = 0;
        long storedRevision = 0;
        while (DateTime.UtcNow < deadline)
        {
            await using var db = _factory.CreateDbContext();
            var stored = await db.PlayerStates.AsNoTracking().SingleAsync(cancellationToken);
            storedVolume = stored.Volume;
            storedRevision = stored.VolumeRevision;
            if (storedVolume == 63f && storedRevision == result.VolumeRevision)
            {
                break;
            }
            await Task.Delay(50, cancellationToken);
        }

        Assert.Equal(63f, storedVolume);
        Assert.Equal(result.VolumeRevision, storedRevision);
    }

    [Fact]
    public async Task Seek_bumps_revision_and_keeps_playback_state()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await _stateManager.InitializeAsync();
        var queueItem = await AddQueueItemAsync(cancellationToken);
        await _stateManager.StartPlayingAsync(queueItem, notify: false);
        var before = await _stateManager.GetStateAsync();
        var broadcasted = new List<PlayerState>();
        _stateManager.StateChanged += (state, _) =>
        {
            broadcasted.Add(state);
            return Task.CompletedTask;
        };

        await CreatePlayback().SeekAsync(42.5, cancellationToken);

        var after = await _stateManager.GetStateAsync();
        Assert.Equal(TimeSpan.FromSeconds(42.5), after.CurrentTrackProgress);
        Assert.Equal(before.SeekRevision + 1, after.SeekRevision);
        Assert.Equal(PlaybackState.Playing, after.State);
        Assert.Single(broadcasted);
        Assert.Equal(after.SeekRevision, broadcasted[0].SeekRevision);
    }

    [Fact]
    public async Task Track_progress_does_not_bump_seek_revision_and_paused_position_is_forced()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await _stateManager.InitializeAsync();
        var queueItem = await AddQueueItemAsync(cancellationToken);
        await _stateManager.StartPlayingAsync(queueItem, notify: false);
        await _stateManager.UpdateCurrentTrackProgressAsync(
            TimeSpan.FromSeconds(10),
            notify: false
        );
        var before = await _stateManager.GetStateAsync();
        var broadcasted = new List<PlayerState>();
        _stateManager.StateChanged += (state, _) =>
        {
            broadcasted.Add(state);
            return Task.CompletedTask;
        };
        var playback = CreatePlayback();

        await playback.TrackProgressAsync(11, null, cancellationToken);
        var afterPlaying = await _stateManager.GetStateAsync();
        Assert.Equal(before.SeekRevision, afterPlaying.SeekRevision);
        Assert.Single(broadcasted);

        await playback.TrackProgressAsync(11.5, null, cancellationToken);
        Assert.Single(broadcasted);

        await _stateManager.SetPausedAsync(true, notify: false);
        await playback.TrackProgressAsync(11.75, null, cancellationToken);

        Assert.Equal(2, broadcasted.Count);
        Assert.Equal(PlaybackState.Paused, broadcasted[1].State);
        Assert.Equal(TimeSpan.FromSeconds(11.75), broadcasted[1].CurrentTrackProgress);
        Assert.Equal(before.SeekRevision, broadcasted[1].SeekRevision);
    }

    private async Task<QueueItem> AddQueueItemAsync(CancellationToken cancellationToken)
    {
        var queue = new SoundRequestUserQueue(_factory, _lifetime, _stateManager);
        var item = await queue.AddToQueueAsync(
            new BaseTrackInfo
            {
                TrackName = "Трек",
                Url = new Uri("https://www.youtube.com/watch?v=dQw4w9WgXcQ"),
                VideoId = "dQw4w9WgXcQ",
                Duration = TimeSpan.FromMinutes(3),
            },
            "viewer",
            DateTime.UtcNow
        );
        cancellationToken.ThrowIfCancellationRequested();
        return item;
    }

    private SoundRequestPlayback CreatePlayback() =>
        new(_stateManager, Mock.Of<IPlayerController>(), new TrackEventRelay());
}
