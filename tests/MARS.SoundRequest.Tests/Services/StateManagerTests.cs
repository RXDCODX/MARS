using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Tests.Grpc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.SoundRequest.Tests.Services;

public class StateManagerTests : IDisposable
{
    private readonly TestDbContextFactory _factory = new();
    private readonly TestHostApplicationLifetime _lifetime = new();

    public StateManagerTests()
    {
        using var database = _factory.CreateDbContext();
        database.Tracks.RemoveRange(database.Tracks);
        database.QueueItems.RemoveRange(database.QueueItems);
        database.PlayerStates.RemoveRange(database.PlayerStates);
        database.SaveChanges();
    }

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task InitializeAsync_WhenNoStateInDb_CreatesDefaultState()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var manager = CreateManager();

        await manager.InitializeAsync();
        var state = await manager.GetStateAsync();

        Assert.Equal(PlaybackState.Stopped, state.State);
        Assert.Equal(100f, state.Volume);

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        Assert.Single(await db.PlayerStates.ToListAsync(cancellationToken));
    }

    [Fact]
    public async Task SetVolumeAsync_ClampsValueToRange()
    {
        using var manager = CreateManager();
        await manager.InitializeAsync();

        await manager.SetVolumeAsync(300f);
        var high = await manager.GetStateAsync();
        await manager.SetVolumeAsync(-10f);
        var low = await manager.GetStateAsync();

        Assert.Equal(100f, high.Volume);
        Assert.Equal(0f, low.Volume);
    }

    [Fact]
    public async Task StartPlayingAndStopPlayback_UpdatesCurrentItemAndClearsState()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var manager = CreateManager();
        await manager.InitializeAsync();
        var queueItem = await AddQueueItemAsync(cancellationToken);

        await manager.StartPlayingAsync(queueItem);
        var started = await manager.GetStateAsync();

        Assert.Equal(PlaybackState.Playing, started.State);
        Assert.Equal(queueItem.Id, started.CurrentQueueItemId);
        Assert.Equal(TimeSpan.Zero, started.CurrentTrackProgress);

        await manager.StopPlaybackAsync();
        var stopped = await manager.GetStateAsync();

        Assert.Equal(PlaybackState.Stopped, stopped.State);
        Assert.Null(stopped.CurrentQueueItemId);
        Assert.Null(stopped.CurrentTrackProgress);
    }

    [Fact]
    public async Task UpdateStateAsync_NotifiesSubscribersWithExcludeConnectionId()
    {
        using var manager = CreateManager();
        await manager.InitializeAsync();

        var notified = false;
        string? exclude = null;
        manager.StateChanged += (_, exId) =>
        {
            notified = true;
            exclude = exId;
            return Task.CompletedTask;
        };

        await manager.SetMutedAsync(true, notify: true, excludeSubscriberId: "c-1");

        Assert.True(notified);
        Assert.Equal("c-1", exclude);
    }

    [Fact]
    public async Task SetMutedAsync_PersistsStateInDatabase()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var manager = CreateManager();
        await manager.InitializeAsync();

        await manager.SetMutedAsync(true);

        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var dbState = await db.PlayerStates.AsNoTracking().FirstAsync(cancellationToken);
        Assert.True(dbState.IsMuted);
    }

    private StateManager CreateManager() =>
        new(_factory, _lifetime, NullLogger<StateManager>.Instance);

    private async Task<QueueItem> AddQueueItemAsync(CancellationToken cancellationToken)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var track = new BaseTrackInfo
        {
            Id = Guid.NewGuid(),
            TrackName = "Track",
            Url = new Uri("https://example.com/track"),
        };
        var queueItem = new QueueItem
        {
            Id = Guid.NewGuid(),
            TrackId = track.Id,
            Track = track,
            QueueOrder = 0,
            RequestedByTwitchId = "user-1",
        };
        db.Tracks.Add(track);
        db.QueueItems.Add(queueItem);
        await db.SaveChangesAsync(cancellationToken);
        return queueItem;
    }
}
