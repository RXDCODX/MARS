using MARS.Admin.Api.Contracts;
using MARS.Admin.Api.Controllers;
using MARS.Admin.Domain.Entities;
using MARS.Admin.Tests.Services;
using MARS.Shared.Constants.Admin;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wolverine;

namespace MARS.Admin.Tests.Controllers;

public class RootStateThemePublishTests
{
    [Fact]
    public async Task PublishesOnlyPublicThemeKeys()
    {
        var published = new List<RootStateChangedEvent>();
        var bus = new Mock<IMessageBus>();
        bus.Setup(instance =>
                instance.PublishAsync(It.IsAny<object>(), It.IsAny<DeliveryOptions>())
            )
            .Returns(ValueTask.CompletedTask)
            .Callback(
                (object message, DeliveryOptions? _) =>
                {
                    if (message is RootStateChangedEvent change)
                    {
                        published.Add(change);
                    }
                }
            );
        var controller = new RootStateController(
            new AdminDbContextFactory(),
            Mock.Of<IBusinessActivityLogger>(),
            NullLogger<RootStateController>.Instance,
            bus.Object
        );
        var cancellationToken = TestContext.Current.CancellationToken;

        await controller.UpsertKey(
            new RootState { Name = RootStateKeys.SoundRequestLayout, Value = "hud" },
            cancellationToken
        );
        await controller.UpsertKey(
            new RootState { Name = "SecretKey", Value = "hidden" },
            cancellationToken
        );
        await controller.UpdateValue(
            RootStateKeys.SoundRequestLayout,
            new UpdateValueRequest { Value = "deck" },
            cancellationToken
        );
        await controller.UpsertKey(
            new RootState { Name = RootStateKeys.SoundRequestOverlayVariant, Value = "ticker" },
            cancellationToken
        );
        await controller.DeleteKey(RootStateKeys.SoundRequestOverlayVariant, cancellationToken);

        Assert.Equal(4, published.Count);
        Assert.Equal(RootStateKeys.SoundRequestLayout, published[0].Name);
        Assert.Equal("hud", published[0].Value);
        Assert.Equal("created", published[0].ChangeKind);
        Assert.Equal("deck", published[1].Value);
        Assert.Equal("updated", published[1].ChangeKind);
        Assert.Equal(RootStateKeys.SoundRequestOverlayVariant, published[2].Name);
        Assert.Equal("ticker", published[2].Value);
        Assert.Equal("created", published[2].ChangeKind);
        Assert.Equal(RootStateKeys.SoundRequestOverlayVariant, published[3].Name);
        Assert.Equal("deleted", published[3].ChangeKind);
    }
}
