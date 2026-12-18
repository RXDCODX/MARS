using System.Reflection;
using MARS.Platform.Infrastructure.Events;
using MARS.Platform.Infrastructure.Postgres.Extensions;
using MARS.Shared.Contracts.SoundRequest;
using MARS.Shared.Kernel.Observability;
using MARS.SoundRequest.Application.Models;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Domain.Entities;
using MARS.SoundRequest.Infrastructure.Data;
using MARS.SoundRequest.Infrastructure.Services;
using MARS.SoundRequest.Tests.Grpc;
using MARS.TestKit;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// Ретрансляция событий трека: старт, ошибка и окончание должны доходить до
/// состояния и очереди, иначе трек не перейдёт дальше.
/// </summary>
public class MainPlayerInternalsTests : IDisposable
{
    private readonly TestDbContextFactory _factory;
    private readonly TestHostApplicationLifetime _lifetime = new();
    private readonly StateManager _stateManager;
    private readonly MainPlayer _player;

    public MainPlayerInternalsTests()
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

        _stateManager = new StateManager(_factory, _lifetime, NullLogger<StateManager>.Instance);

        _player = new MainPlayer(
            _stateManager,
            new Mock<SoundRequestNotifier>(new EventBroadcaster<SoundRequestEvent>()).Object,
            new TrackEventRelay(),
            new SoundRequestUserQueue(_factory, _lifetime, _stateManager),
            _factory,
            _lifetime,
            new Mock<IMarsSchemaReady<MediaDbContext>>().Object,
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<MainPlayer>.Instance
        );
    }

    public void Dispose()
    {
        _stateManager.Dispose();
    }

    [Fact]
    public async Task StartedEventReachesThePlayer()
    {
        var queue = new SoundRequestUserQueue(_factory, _lifetime, _stateManager);
        var item = await queue.AddToQueueAsync(Track("трек"), "viewer", DateTime.UtcNow);
        await _player.PlayAsync(item, TestContext.Current.CancellationToken);

        await Relay("TrackEventRelayOnStarted", Track("трек"));

        Assert.Equal(PlaybackState.Playing, _player.GetState().State);
    }

    [Fact]
    public async Task ErrorEventStopsPlayback()
    {
        var queue = new SoundRequestUserQueue(_factory, _lifetime, _stateManager);
        var first = await queue.AddToQueueAsync(Track("трек"), "viewer", DateTime.UtcNow);
        await _player.PlayAsync(first, TestContext.Current.CancellationToken);

        await Relay("TrackEventRelayOnError", Track("трек"));

        Assert.NotEqual(PlaybackState.Playing, _player.GetState().State);
    }

    [Fact]
    public async Task EndedEventIsHandled()
    {
        var track = Track("трек");

        await InvokeAsync("TrackEventRelayOnEnded", [track]);
    }

    private static BaseTrackInfo Track(string name) =>
        new()
        {
            TrackName = name,
            Url = new Uri($"https://mars.example.org/{name}"),
            VideoId = Guid.NewGuid().ToString("N"),
            Duration = TimeSpan.FromMinutes(3),
        };

    private Task Relay(string name, BaseTrackInfo track)
    {
        var method = typeof(MainPlayer).GetMethod(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic
        )!;

        return (Task)method.Invoke(_player, [track])!;
    }

    private Task InvokeAsync(string name, object?[] arguments)
    {
        var method = typeof(MainPlayer).GetMethod(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic
        )!;

        return (Task)method.Invoke(_player, arguments)!;
    }
}
