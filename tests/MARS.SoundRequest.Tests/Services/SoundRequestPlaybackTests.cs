using MARS.SoundRequest.Application.Ports;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Tests.Grpc;
using MARS.TestKit;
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
}
