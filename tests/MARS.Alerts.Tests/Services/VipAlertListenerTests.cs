using System.Text.Json;
using MARS.Alerts.Application.TwitchRewards.Listeners;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Alerts.Tests.Services;

/// <summary>
/// Получение VIP на канале превращается в событие оверлея VipAlert с ником зрителя.
/// </summary>
public class VipAlertListenerTests
{
    [Fact]
    public async Task VipGrant_IsBroadcastWithTwitchDisplayName()
    {
        var overlay = new TestOverlayHub();
        VipAlertEvent? sent = null;
        overlay
            .ClientsMock.Setup(client => client.VipAlert(It.IsAny<VipAlertEvent>()))
            .Callback<VipAlertEvent>(payload => sent = payload)
            .Returns(Task.CompletedTask);
        var listener = CreateListener(overlay);

        await listener.Handle(Notification(), TestContext.Current.CancellationToken);

        Assert.NotNull(sent);
        Assert.Equal("PyroKxnezxz", sent!.DisplayName);
    }

    [Fact]
    public async Task VipGrant_WithoutDisplayName_IsSkipped()
    {
        var overlay = new TestOverlayHub();
        var listener = CreateListener(overlay);

        await listener.Handle(
            Notification(rawJson: """{"payload":{"event":{}}}"""),
            TestContext.Current.CancellationToken
        );

        overlay.ClientsMock.Verify(
            client => client.VipAlert(It.IsAny<VipAlertEvent>()),
            Times.Never
        );
    }

    [Theory]
    [InlineData("channel.vip.remove", "notification")]
    [InlineData("channel.vip.add", "webhook_callback_verification")]
    public async Task OtherFrames_AreIgnored(string subscriptionType, string messageType)
    {
        var overlay = new TestOverlayHub();
        var listener = CreateListener(overlay);

        await listener.Handle(
            Notification(subscriptionType: subscriptionType, messageType: messageType),
            TestContext.Current.CancellationToken
        );

        overlay.ClientsMock.Verify(
            client => client.VipAlert(It.IsAny<VipAlertEvent>()),
            Times.Never
        );
    }

    [Fact]
    public async Task MalformedPayload_IsSkipped()
    {
        var overlay = new TestOverlayHub();
        var listener = CreateListener(overlay);

        await listener.Handle(
            Notification(rawJson: """{"payload":"broken"}"""),
            TestContext.Current.CancellationToken
        );

        overlay.ClientsMock.Verify(
            client => client.VipAlert(It.IsAny<VipAlertEvent>()),
            Times.Never
        );
    }

    [Fact]
    public async Task NullFrame_IsIgnored()
    {
        var overlay = new TestOverlayHub();
        var listener = CreateListener(overlay);

        await listener.Handle(null!, TestContext.Current.CancellationToken);

        overlay.ClientsMock.Verify(
            client => client.VipAlert(It.IsAny<VipAlertEvent>()),
            Times.Never
        );
    }

    private static VipAlertListener CreateListener(TestOverlayHub overlay) =>
        new(overlay.Context, NullLogger<VipAlertListener>.Instance);

    private static EventSubRawEvent Notification(
        string subscriptionType = "channel.vip.add",
        string messageType = "notification",
        string rawJson = """{"payload":{"event":{"user_name":"PyroKxnezxz"}}}"""
    )
    {
        using var document = JsonDocument.Parse(rawJson);

        return new EventSubRawEvent
        {
            MessageType = messageType,
            SubscriptionType = subscriptionType,
            EventName = subscriptionType,
            Raw = document.RootElement.Clone(),
        };
    }
}
