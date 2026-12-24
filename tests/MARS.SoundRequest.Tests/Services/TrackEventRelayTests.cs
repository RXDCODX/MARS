using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Domain.Entities;

namespace MARS.SoundRequest.Tests.Services;

public class TrackEventRelayTests
{
    [Fact]
    public async Task OnStartedInvoke_WhenHandlerSubscribed_InvokesHandler()
    {
        var service = new TrackEventRelay();
        BaseTrackInfo? received = null;
        service.OnStarted += info =>
        {
            received = info;
            return Task.CompletedTask;
        };

        var track = Track("Test Track");

        await service.OnStartedInvoke(track);

        Assert.Same(track, received);
    }

    [Fact]
    public async Task OnStartedInvoke_WhenNoHandlerSubscribed_DoesNotThrow()
    {
        var service = new TrackEventRelay();

        await service.OnStartedInvoke(Track("Test Track"));
    }

    [Fact]
    public async Task OnEndedInvoke_WhenHandlerSubscribed_InvokesHandler()
    {
        var service = new TrackEventRelay();
        BaseTrackInfo? received = null;
        service.OnEnded += info =>
        {
            received = info;
            return Task.CompletedTask;
        };

        var track = Track("Ended Track");

        await service.OnEndedInvoke(track);

        Assert.Same(track, received);
    }

    [Fact]
    public async Task OnEndedInvoke_WhenNoHandlerSubscribed_DoesNotThrow()
    {
        var service = new TrackEventRelay();

        await service.OnEndedInvoke(Track("Ended Track"));
    }

    [Fact]
    public async Task OnErrorInvoke_WhenHandlerSubscribed_InvokesHandler()
    {
        var service = new TrackEventRelay();
        BaseTrackInfo? received = null;
        service.OnError += info =>
        {
            received = info;
            return Task.CompletedTask;
        };

        var track = Track("Error Track");

        await service.OnErrorInvoke(track);

        Assert.Same(track, received);
    }

    [Fact]
    public async Task OnErrorInvoke_WhenNoHandlerSubscribed_DoesNotThrow()
    {
        var service = new TrackEventRelay();

        await service.OnErrorInvoke(Track("Error Track"));
    }

    private static BaseTrackInfo Track(string name) =>
        new()
        {
            Id = Guid.NewGuid(),
            TrackName = name,
            Url = new Uri("https://example.com/track"),
        };
}
