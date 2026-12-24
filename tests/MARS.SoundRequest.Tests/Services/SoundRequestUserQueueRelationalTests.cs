using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Tests.Grpc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// Удаление элементов очереди не должно ломать ссылку PlayerState на текущий
/// трек: состояние снимается до удаления, а внешний ключ остаётся валидным.
/// </summary>
public class SoundRequestUserQueueRelationalTests
{
    private readonly TestDbContextFactory _factory;
    private readonly TestHostApplicationLifetime _lifetime = new();

    public SoundRequestUserQueueRelationalTests()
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
    }

    [Fact]
    public async Task RemoveFromQueueAsync_WhenCurrentItemIsReferencedByState_DoesNotBreakForeignKeys()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ids = await SeedQueueAsync();
        using var stateManager = CreateStateManager();
        await stateManager.InitializeAsync();

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            var currentItem = await db
                .QueueItems.AsNoTracking()
                .Include(q => q.Track)
                .FirstAsync(q => q.Id == ids["Current"], cancellationToken);
            await stateManager.SetCurrentQueueItemAsync(currentItem, notify: false);
        }

        var queue = CreateQueue(stateManager);
        await queue.RemoveFromQueueAsync(ids["Current"]);

        var state = await stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.Stopped, state.State);
        Assert.Null(state.CurrentQueueItemId);

        await using var dbAfter = await _factory.CreateDbContextAsync(cancellationToken);
        Assert.False(
            await dbAfter
                .QueueItems.AsNoTracking()
                .AnyAsync(q => q.Id == ids["Current"], cancellationToken)
        );
    }

    [Fact]
    public async Task RemoveFromQueueAsync_WhenNextItemIsReferencedByState_DoesNotBreakForeignKeys()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ids = await SeedQueueAsync();
        using var stateManager = CreateStateManager();
        await stateManager.InitializeAsync();

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            var currentItem = await db
                .QueueItems.AsNoTracking()
                .Include(q => q.Track)
                .FirstAsync(q => q.Id == ids["Current"], cancellationToken);
            await stateManager.SetCurrentQueueItemAsync(currentItem, notify: false);
        }

        var queue = CreateQueue(stateManager);
        await queue.RemoveFromQueueAsync(ids["Next"]);

        var state = await stateManager.GetStateAsync();
        Assert.Equal(ids["Current"], state.CurrentQueueItemId);

        await using var dbAfter = await _factory.CreateDbContextAsync(cancellationToken);
        Assert.True(
            await dbAfter
                .QueueItems.AsNoTracking()
                .AnyAsync(q => q.Id == ids["Current"], cancellationToken)
        );
        Assert.False(
            await dbAfter
                .QueueItems.AsNoTracking()
                .AnyAsync(q => q.Id == ids["Next"], cancellationToken)
        );
    }

    [Fact]
    public async Task ClearQueueAsync_WhenPlayerStateReferencesQueueItems_DoesNotBreakForeignKeys()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ids = await SeedQueueAsync();
        using var stateManager = CreateStateManager();
        await stateManager.InitializeAsync();

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            var currentItem = await db
                .QueueItems.AsNoTracking()
                .Include(q => q.Track)
                .FirstAsync(q => q.Id == ids["Current"], cancellationToken);
            await stateManager.SetCurrentQueueItemAsync(currentItem, notify: false);
        }

        var queue = CreateQueue(stateManager);
        var removedCount = await queue.ClearQueueAsync();

        Assert.Equal(2, removedCount);

        var state = await stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.Stopped, state.State);
        Assert.Null(state.CurrentQueueItemId);

        await using var dbAfter = await _factory.CreateDbContextAsync(cancellationToken);
        Assert.Empty(await dbAfter.QueueItems.AsNoTracking().ToListAsync(cancellationToken));
    }

    private SoundRequestUserQueue CreateQueue(StateManager? stateManager = null) =>
        new(_factory, _lifetime, stateManager);

    private StateManager CreateStateManager() =>
        new(_factory, _lifetime, NullLogger<StateManager>.Instance);

    private async Task<Dictionary<string, Guid>> SeedQueueAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var ids = new Dictionary<string, Guid>();

        foreach (var (trackName, order) in new[] { ("Current", 0), ("Next", 1) })
        {
            var track = new BaseTrackInfo
            {
                Id = Guid.NewGuid(),
                TrackName = trackName,
                Url = new Uri($"https://mars.example.org/{trackName}"),
                VideoId = Guid.NewGuid().ToString("N"),
                Duration = TimeSpan.FromMinutes(3),
            };
            var item = new QueueItem
            {
                Id = Guid.NewGuid(),
                TrackId = track.Id,
                Track = track,
                QueueOrder = order,
                RequestedByTwitchId = "100",
                RequestedAt = DateTime.UtcNow,
            };

            db.Tracks.Add(track);
            db.QueueItems.Add(item);
            ids[trackName] = item.Id;
        }

        await db.SaveChangesAsync(cancellationToken);
        return ids;
    }
}
