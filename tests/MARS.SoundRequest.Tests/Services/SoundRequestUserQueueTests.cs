using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Tests.Grpc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// Личная очередь зрителя.
///
/// Проверяется, что запросы одного зрителя не мешают чужим, а постановка в начало
/// сдвигает остальных: иначе «поиграй первым» перемешивал бы очередь и два трека
/// оказались бы на одной позиции.
/// </summary>
public class SoundRequestUserQueueTests
{
    private readonly TestDbContextFactory _factory;
    private readonly TestHostApplicationLifetime _lifetime = new();
    private readonly SoundRequestUserQueue _queue;

    public SoundRequestUserQueueTests()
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

        _queue = new SoundRequestUserQueue(
            _factory,
            _lifetime,
            new StateManager(_factory, _lifetime, NullLogger<StateManager>.Instance)
        );
    }

    /// <summary>
    /// В начало очереди попадает тот, кто играет следующим: текущий трек остаётся
    /// на позиции 0, а новый встаёт сразу за ним.
    /// </summary>
    [Fact]
    public async Task TrackCanBePushedToTheFront()
    {
        await _queue.AddToQueueAsync(Track("первый"), "viewer", DateTime.UtcNow);

        var pushed = await _queue.AddToQueueFrontAsync(Track("первым"), "viewer");

        Assert.Equal("первым", pushed.Track!.TrackName);
        Assert.Equal(1, pushed.QueueOrder);
        Assert.Equal("первым", (await _queue.GetNextQueueItemAsync())!.Track!.TrackName);
    }

    /// <summary>
    /// Сдвиг очереди сохраняет порядок: прежний следующий уезжает за новым, а не
    /// теряется или получает ту же позицию.
    /// </summary>
    [Fact]
    public async Task PushingToFrontKeepsOrder()
    {
        await _queue.AddToQueueAsync(Track("первый"), "viewer", DateTime.UtcNow);
        await _queue.AddToQueueAsync(Track("второй"), "viewer", DateTime.UtcNow.AddSeconds(1));
        await _queue.AddToQueueAsync(Track("третий"), "viewer", DateTime.UtcNow.AddSeconds(2));

        await _queue.AddToQueueFrontAsync(Track("первым"), "viewer");

        Assert.Equal(
            ["первый", "первым", "второй", "третий"],
            (await _queue.GetQueueAsync())
                .OrderBy(item => item.QueueOrder)
                .Where(item => item.Track is not null)
                .Select(item => item.Track!.TrackName)
        );
    }

    /// <summary>
    /// Трек без автора не ставится в начало: иначе анонимный запрос вытеснял бы
    /// очередь.
    /// </summary>
    [Fact]
    public async Task AnonymousRequestIsNotPushed()
    {
        await _queue.AddToQueueAsync(Track("первый"), "viewer", DateTime.UtcNow);

        await _queue.AddToQueueFrontAsync(Track("аноним"), "  ");

        Assert.Single(await _queue.GetQueueAsync());
    }

    /// <summary>
    /// Следующий трек — тот, что стоит за текущим: иначе плеер после окончания
    /// начал бы играть уже то, что играет.
    /// </summary>
    [Fact]
    public async Task NextIsTheOneAfterCurrent()
    {
        await _queue.AddToQueueAsync(Track("первый"), "viewer", DateTime.UtcNow);
        await _queue.AddToQueueAsync(Track("второй"), "viewer", DateTime.UtcNow.AddSeconds(1));

        var next = await _queue.GetNextQueueItemAsync();

        Assert.Equal("второй", next!.Track!.TrackName);
    }

    /// <summary>
    /// Без очереди следующего трека нет: плеер должен замолчать, а не повторять
    /// текущий.
    /// </summary>
    [Fact]
    public async Task EmptyQueueHasNoNextTrack()
    {
        Assert.Null(await _queue.GetNextQueueItemAsync());
    }

    /// <summary>
    /// Зритель видит только свои запросы: чужие в его команде отмены выглядели бы
    /// как ошибка.
    /// </summary>
    [Fact]
    public async Task ViewerSeesOnlyOwnRequests()
    {
        await _queue.AddToQueueAsync(Track("мой"), "viewer", DateTime.UtcNow);
        await _queue.AddToQueueAsync(Track("чужой"), "other", DateTime.UtcNow.AddSeconds(1));

        var mine = await _queue.GetUserQueueItemsAsync("viewer");

        Assert.Equal(["мой"], mine.Select(item => item.Track!.TrackName));
    }

    /// <summary>
    /// Без идентификатора зрителя его запросы не ищутся: команда без автора не
    /// принадлежит никому.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task UnknownViewerHasNoItems(string? twitchId)
    {
        await _queue.AddToQueueAsync(Track("мой"), "viewer", DateTime.UtcNow);

        Assert.Empty(await _queue.GetUserQueueItemsAsync(twitchId!));
    }

    [Fact]
    public async Task MovingHistoryItemToFrontNormalizesRemainingHistory()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var current = await _queue.AddToQueueAsync(Track("текущий"), "viewer", DateTime.UtcNow);
        var moved = await _queue.AddToQueueAsync(
            Track("новый"),
            "viewer",
            DateTime.UtcNow.AddSeconds(1)
        );
        var middle = await _queue.AddToQueueAsync(
            Track("старый"),
            "viewer",
            DateTime.UtcNow.AddSeconds(2)
        );
        var oldest = await _queue.AddToQueueAsync(
            Track("древний"),
            "viewer",
            DateTime.UtcNow.AddSeconds(3)
        );

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            var items = await db.QueueItems.ToListAsync(cancellationToken);
            items.Single(item => item.Id == current.Id).QueueOrder = 0;
            items.Single(item => item.Id == moved.Id).QueueOrder = -3;
            items.Single(item => item.Id == middle.Id).QueueOrder = -5;
            items.Single(item => item.Id == oldest.Id).QueueOrder = -9;
            await db.SaveChangesAsync(cancellationToken);
        }

        var result = await _queue.MoveToFrontAndPlayAsync(moved.Id);

        Assert.Equal("новый", result!.Track!.TrackName);
        Assert.Equal(0, result.QueueOrder);

        await using (var db = await _factory.CreateDbContextAsync(cancellationToken))
        {
            var orders = await db
                .QueueItems.AsNoTracking()
                .ToDictionaryAsync(item => item.Id, item => item.QueueOrder, cancellationToken);

            Assert.Equal(1, orders[current.Id]);
            Assert.Equal(-1, orders[middle.Id]);
            Assert.Equal(-2, orders[oldest.Id]);
        }
    }

    [Fact]
    public async Task GetQueueCountAsync_CountsOnlyNonNegativeOrders()
    {
        await SeedQueueAsync();
        var queue = CreateQueue();

        var count = await queue.GetQueueCountAsync();

        Assert.Equal(2, count);
    }

    [Fact]
    public async Task GetCurrentQueueItemAsync_ReturnsOrderZeroItem()
    {
        await SeedQueueAsync();
        var queue = CreateQueue();

        var current = await queue.GetCurrentQueueItemAsync();

        Assert.NotNull(current);
        Assert.Equal(0, current!.QueueOrder);
        Assert.Equal("100", current.RequestedByTwitchId);
        Assert.NotNull(current.Track);
    }

    [Fact]
    public async Task GetQueueItemByIdAsync_ReturnsExpectedItem()
    {
        var ids = await SeedQueueAsync();
        var queue = CreateQueue();

        var item = await queue.GetQueueItemByIdAsync(ids["Track A"]);

        Assert.NotNull(item);
        Assert.Equal(ids["Track A"], item!.Id);
        Assert.Equal("Track A", item.Track!.TrackName);
    }

    [Fact]
    public async Task RemoveFromQueueAsync_WhenRemovingMiddleItem_ShiftsFollowingOrders()
    {
        var ids = await SeedQueueWithExplicitOrdersAsync(
            ("History", -1, "100"),
            ("Current", 0, "100"),
            ("Middle", 1, "101"),
            ("Last", 2, "101")
        );
        var queue = CreateQueue();

        await queue.RemoveFromQueueAsync(ids["Middle"]);

        var orders = await GetQueueOrdersAsync();

        Assert.False(orders.ContainsKey("Middle"));
        Assert.Equal(-1, orders["History"]);
        Assert.Equal(0, orders["Current"]);
        Assert.Equal(1, orders["Last"]);
    }

    [Fact]
    public async Task ShiftQueueAndGetCurrentAsync_ShiftsWholeQueueAndReturnsOrderZeroItem()
    {
        await SeedQueueWithExplicitOrdersAsync(
            ("History", -1, "100"),
            ("Current", 0, "100"),
            ("Next", 1, "101")
        );
        var queue = CreateQueue();

        var current = await queue.ShiftQueueAndGetCurrentAsync();

        Assert.NotNull(current);
        Assert.Equal("Next", current!.Track!.TrackName);
        Assert.Equal(0, current.QueueOrder);

        var orders = await GetQueueOrdersAsync();

        Assert.Equal(-2, orders["History"]);
        Assert.Equal(-1, orders["Current"]);
        Assert.Equal(0, orders["Next"]);
    }

    [Fact]
    public async Task RemoveFromQueueAsync_WhenItemDoesNotExist_DoesNotChangeQueue()
    {
        var ids = await SeedQueueAsync();
        var queue = CreateQueue();

        await queue.RemoveFromQueueAsync(Guid.NewGuid());

        var queueItems = await queue.GetQueueAsync();
        Assert.Equal(2, queueItems.Count);
        Assert.Contains(queueItems, item => item.QueueOrder == 0);
        Assert.Contains(queueItems, item => item.QueueOrder == 1);

        var orders = await GetQueueOrdersAsync();
        Assert.Equal(-1, orders["Track H"]);
        Assert.Equal(0, orders["Track A"]);
        Assert.Equal(1, orders["Track B"]);
    }

    [Fact]
    public async Task RemoveFromQueueAsync_WhenRemovingCurrentItem_ClearsPlayerState()
    {
        var ids = await SeedQueueWithExplicitOrdersAsync(
            ("History", -1, "100"),
            ("Current", 0, "100"),
            ("Next", 1, "101")
        );
        using var stateManager = CreateStateManager();
        await stateManager.InitializeAsync();

        await using (
            var db = await _factory.CreateDbContextAsync(TestContext.Current.CancellationToken)
        )
        {
            var currentItem = await db
                .QueueItems.AsNoTracking()
                .Include(q => q.Track)
                .FirstAsync(q => q.Id == ids["Current"], TestContext.Current.CancellationToken);
            await stateManager.SetCurrentQueueItemAsync(currentItem, notify: false);
        }

        var queue = CreateQueue(stateManager);
        await queue.RemoveFromQueueAsync(ids["Current"]);

        var state = await stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.Stopped, state.State);
        Assert.Null(state.CurrentQueueItemId);

        var orders = await GetQueueOrdersAsync();
        Assert.False(orders.ContainsKey("Current"));
        Assert.Equal(-1, orders["History"]);
        Assert.Equal(0, orders["Next"]);
    }

    [Fact]
    public async Task RemoveFromQueueAsync_WhenRemovingNextItem_ClearsOnlyNextReference()
    {
        var ids = await SeedQueueWithExplicitOrdersAsync(
            ("History", -1, "100"),
            ("Current", 0, "100"),
            ("Next", 1, "101")
        );
        using var stateManager = CreateStateManager();
        await stateManager.InitializeAsync();

        await using (
            var db = await _factory.CreateDbContextAsync(TestContext.Current.CancellationToken)
        )
        {
            var currentItem = await db
                .QueueItems.AsNoTracking()
                .Include(q => q.Track)
                .FirstAsync(q => q.Id == ids["Current"], TestContext.Current.CancellationToken);
            await stateManager.SetCurrentQueueItemAsync(currentItem, notify: false);
        }

        var queue = CreateQueue(stateManager);
        await queue.RemoveFromQueueAsync(ids["Next"]);

        var state = await stateManager.GetStateAsync();
        Assert.Equal(PlaybackState.WaitingForTrack, state.State);
        Assert.Equal(ids["Current"], state.CurrentQueueItemId);

        var orders = await GetQueueOrdersAsync();
        Assert.False(orders.ContainsKey("Next"));
        Assert.Equal(-1, orders["History"]);
        Assert.Equal(0, orders["Current"]);
    }

    [Fact]
    public async Task MoveToFrontAndPlayAsync_WhenItemDoesNotExist_ReturnsNull()
    {
        await SeedQueueAsync();
        var queue = CreateQueue();

        var result = await queue.MoveToFrontAndPlayAsync(Guid.NewGuid());

        Assert.Null(result);
    }

    [Fact]
    public async Task MoveToFrontAndPlayAsync_WhenItemIsAtQueuePosition1_MovesToFrontCorrectly()
    {
        var ids = await SeedQueueWithExplicitOrdersAsync(
            ("History", -1, "100"),
            ("Current", 0, "100"),
            ("Next", 1, "101"),
            ("Later", 2, "101")
        );
        var queue = CreateQueue();

        var movedItem = await queue.MoveToFrontAndPlayAsync(ids["Next"]);

        Assert.NotNull(movedItem);
        Assert.Equal("Next", movedItem!.Track!.TrackName);
        Assert.Equal(0, movedItem.QueueOrder);

        var orders = await GetQueueOrdersAsync();
        Assert.Equal(-2, orders["History"]);
        Assert.Equal(-1, orders["Current"]);
        Assert.Equal(0, orders["Next"]);
        Assert.Equal(1, orders["Later"]);
    }

    [Fact]
    public async Task MoveToFrontAndPlayAsync_WhenTrackInQueuePosition2_MovesWithCorrectShift()
    {
        var ids = await SeedQueueWithExplicitOrdersAsync(
            ("History", -1, "100"),
            ("Current", 0, "100"),
            ("Next", 1, "101"),
            ("Select", 2, "101"),
            ("Later", 3, "101")
        );
        var queue = CreateQueue();

        var movedItem = await queue.MoveToFrontAndPlayAsync(ids["Select"]);

        Assert.NotNull(movedItem);
        Assert.Equal("Select", movedItem!.Track!.TrackName);
        Assert.Equal(0, movedItem.QueueOrder);

        var orders = await GetQueueOrdersAsync();
        Assert.Equal(-2, orders["History"]);
        Assert.Equal(-1, orders["Current"]);
        Assert.Equal(1, orders["Next"]);
        Assert.Equal(0, orders["Select"]);
        Assert.Equal(2, orders["Later"]);
    }

    [Fact]
    public async Task MoveToFrontAndPlayAsync_WhenCurrentItemIsZero_ReturnsNull()
    {
        var ids = await SeedQueueWithExplicitOrdersAsync(
            ("History", -1, "100"),
            ("Current", 0, "100"),
            ("Next", 1, "101")
        );
        var queue = CreateQueue();

        var result = await queue.MoveToFrontAndPlayAsync(ids["Current"]);

        Assert.Null(result);
    }

    [Fact]
    public async Task MoveQueueItemToPositionAsync_MoveWithinQueue_ShiftsOthers()
    {
        var ids = await SeedQueueWithExplicitOrdersAsync(
            ("History", -1, "100"),
            ("Current", 0, "100"),
            ("A", 1, "101"),
            ("B", 2, "101"),
            ("C", 3, "101"),
            ("D", 4, "101")
        );
        var queue = CreateQueue();

        var moved = await queue.MoveQueueItemToPositionAsync(
            ids["D"],
            1,
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(moved);
        Assert.Equal("D", moved!.Track!.TrackName);
        Assert.Equal(1, moved.QueueOrder);

        var orders = await GetQueueOrdersAsync();
        Assert.Equal(-1, orders["History"]);
        Assert.Equal(0, orders["Current"]);
        Assert.Equal(1, orders["D"]);
        Assert.Equal(2, orders["A"]);
        Assert.Equal(3, orders["B"]);
        Assert.Equal(4, orders["C"]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task MoveQueueItemToPositionAsync_FromHistory_InsertsAndShifts(int newPosition)
    {
        var ids = await SeedQueueWithExplicitOrdersAsync(
            ("OldHistory", -2, "100"),
            ("History", -1, "100"),
            ("Current", 0, "100"),
            ("Next", 1, "101")
        );
        var queue = CreateQueue();

        var moved = await queue.MoveQueueItemToPositionAsync(
            ids["History"],
            newPosition,
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(moved);
        Assert.Equal(1, moved!.QueueOrder);

        var orders = await GetQueueOrdersAsync();
        Assert.Equal(-1, orders["OldHistory"]);
        Assert.Equal(0, orders["Current"]);
        Assert.Equal(1, orders["History"]);
        Assert.Equal(2, orders["Next"]);
    }

    [Fact]
    public async Task MoveQueueItemToPositionAsync_WhenCurrentExists_MovesLaterItemToNextAfterCurrent()
    {
        var ids = await SeedQueueWithExplicitOrdersAsync(
            ("Current", 0, "100"),
            ("Next", 1, "101"),
            ("Later", 2, "101")
        );
        var queue = CreateQueue();

        var moved = await queue.MoveQueueItemToPositionAsync(
            ids["Later"],
            0,
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(moved);
        Assert.Equal(0, moved!.QueueOrder);

        var orders = await GetQueueOrdersAsync();
        Assert.Equal(1, orders["Current"]);
        Assert.Equal(2, orders["Next"]);
        Assert.Equal(0, orders["Later"]);
    }

    [Fact]
    public async Task MoveQueueItemToPositionAsync_WhenPlayerStopped_MovesLaterItemToPositionZero()
    {
        var ids = await SeedQueueWithExplicitOrdersAsync(
            ("Current", 0, "100"),
            ("Next", 1, "101"),
            ("Later", 2, "101")
        );
        using var stateManager = CreateStateManager();
        await stateManager.InitializeAsync();
        await stateManager.SetPlaybackStateAsync(PlaybackState.Stopped, notify: false);
        var queue = CreateQueue(stateManager);

        var moved = await queue.MoveQueueItemToPositionAsync(
            ids["Later"],
            0,
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(moved);
        Assert.Equal(0, moved!.QueueOrder);

        var orders = await GetQueueOrdersAsync();
        Assert.Equal(0, orders["Later"]);
        Assert.Equal(1, orders["Current"]);
        Assert.Equal(2, orders["Next"]);
    }

    [Theory]
    [InlineData(PlaybackState.Playing)]
    [InlineData(PlaybackState.Paused)]
    [InlineData(PlaybackState.SwitchingTrack)]
    public async Task MoveQueueItemToPositionAsync_WhenPlayerActive_RejectsPositionZero(
        PlaybackState playbackState
    )
    {
        var ids = await SeedQueueWithExplicitOrdersAsync(
            ("Current", 0, "100"),
            ("Next", 1, "101"),
            ("Later", 2, "101")
        );
        using var stateManager = CreateStateManager();
        await stateManager.InitializeAsync();

        await using (
            var db = await _factory.CreateDbContextAsync(TestContext.Current.CancellationToken)
        )
        {
            var currentItem = await db
                .QueueItems.AsNoTracking()
                .Include(q => q.Track)
                .FirstAsync(q => q.Id == ids["Current"], TestContext.Current.CancellationToken);
            await stateManager.SetCurrentQueueItemAsync(currentItem, notify: false);
        }

        await stateManager.SetPlaybackStateAsync(playbackState, notify: false);
        var queue = CreateQueue(stateManager);
        var ordersBefore = await GetQueueOrdersAsync();

        var exception = await Assert.ThrowsAnyAsync<Exception>(() =>
            queue.MoveQueueItemToPositionAsync(
                ids["Later"],
                0,
                TestContext.Current.CancellationToken
            )
        );

        Assert.Contains("не можешь менять текущий трек", exception.Message);
        var ordersAfter = await GetQueueOrdersAsync();
        Assert.Equal(
            ordersBefore.OrderBy(entry => entry.Key),
            ordersAfter.OrderBy(entry => entry.Key)
        );
    }

    [Fact]
    public async Task RemoveFromQueueAsync_RepeatedCalls_AreIdempotent()
    {
        var ids = await SeedQueueWithExplicitOrdersAsync(
            ("History", -1, "100"),
            ("Current", 0, "100"),
            ("Middle", 1, "101"),
            ("Last", 2, "101")
        );
        var queue = CreateQueue();

        await queue.RemoveFromQueueAsync(ids["Middle"]);

        var ordersAfterFirst = await GetQueueOrdersAsync();
        Assert.False(ordersAfterFirst.ContainsKey("Middle"));
        Assert.Equal(-1, ordersAfterFirst["History"]);
        Assert.Equal(0, ordersAfterFirst["Current"]);
        Assert.Equal(1, ordersAfterFirst["Last"]);

        await queue.RemoveFromQueueAsync(ids["Middle"]);

        var ordersAfterSecond = await GetQueueOrdersAsync();
        Assert.False(ordersAfterSecond.ContainsKey("Middle"));
        Assert.Equal(-1, ordersAfterSecond["History"]);
        Assert.Equal(0, ordersAfterSecond["Current"]);
        Assert.Equal(1, ordersAfterSecond["Last"]);
    }

    private SoundRequestUserQueue CreateQueue(StateManager? stateManager = null) =>
        new(_factory, _lifetime, stateManager);

    private StateManager CreateStateManager() =>
        new(_factory, _lifetime, NullLogger<StateManager>.Instance);

    private async Task<Dictionary<string, Guid>> SeedQueueAsync() =>
        await SeedQueueWithExplicitOrdersAsync(
            ("Track A", 0, "100"),
            ("Track B", 1, "101"),
            ("Track H", -1, "100")
        );

    private async Task<Dictionary<string, Guid>> SeedQueueWithExplicitOrdersAsync(
        params (string trackName, int order, string twitchId)[] entries
    )
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var ids = new Dictionary<string, Guid>();

        foreach (var entry in entries)
        {
            var track = Track(entry.trackName);
            track.Id = Guid.NewGuid();
            var item = new QueueItem
            {
                Id = Guid.NewGuid(),
                TrackId = track.Id,
                Track = track,
                QueueOrder = entry.order,
                RequestedByTwitchId = entry.twitchId,
                RequestedAt = DateTime.UtcNow,
            };

            db.Tracks.Add(track);
            db.QueueItems.Add(item);
            ids[entry.trackName] = item.Id;
        }

        await db.SaveChangesAsync(cancellationToken);
        return ids;
    }

    private async Task<Dictionary<string, int>> GetQueueOrdersAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        var items = await db
            .QueueItems.AsNoTracking()
            .Include(q => q.Track)
            .ToListAsync(cancellationToken);

        return items.ToDictionary(item => item.Track!.TrackName, item => item.QueueOrder);
    }

    private static BaseTrackInfo Track(string name) =>
        new()
        {
            TrackName = name,
            Url = new Uri($"https://mars.example.org/{name}"),
            VideoId = Guid.NewGuid().ToString("N"),
            Duration = TimeSpan.FromMinutes(3),
        };
}
