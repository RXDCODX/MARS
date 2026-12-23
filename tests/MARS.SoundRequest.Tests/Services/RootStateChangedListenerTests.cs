using MARS.Platform.Infrastructure.Events;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Contracts.SoundRequest;
using MARS.SoundRequest.Application.Services;
using MARS.SoundRequest.Host.Services.Messaging;

namespace MARS.SoundRequest.Tests.Services;

public class RootStateChangedListenerTests
{
    [Fact]
    public async Task EventFromAdminBecomesSoundRequestHubEvent()
    {
        var broadcaster = new EventBroadcaster<SoundRequestEvent>();
        var listener = new RootStateChangedListener(new SoundRequestNotifier(broadcaster));
        using var subscription = broadcaster.Subscribe("client");

        await listener.Handle(
            new ConstantOverrideChangedEvent
            {
                Key = "SOUND_REQUEST_LAYOUT",
                Value = "bento",
                ChangeKind = "updated",
            },
            TestContext.Current.CancellationToken
        );

        var message = await subscription.Reader.ReadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(SoundRequestEvent.EventOneofCase.RootStateChanged, message.EventCase);
        Assert.Equal("SOUND_REQUEST_LAYOUT", message.RootStateChanged!.Name);
        Assert.Equal("bento", message.RootStateChanged!.Value);
    }
}
