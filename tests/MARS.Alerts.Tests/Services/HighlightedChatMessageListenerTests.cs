using MARS.Alerts.Application.TwitchRewards.Listeners;
using MARS.Alerts.Application.TwitchRewards.Services;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Alerts.Tests.Services;

/// <summary>
/// Подсвеченное сообщение чата уходит в оверлей событием <c>Highlite</c>.
/// </summary>
public class HighlightedChatMessageListenerTests
{
    [Fact]
    public async Task HighlightedChatMessageListener_BroadcastsHighlite()
    {
        var overlay = new TestOverlayHub();
        var listener = CreateListener(overlay, rickRollChance: "0");

        await listener.Handle(
            new ChatEventMessageEvent
            {
                Id = "message-1",
                UserId = "123456789",
                UserName = "viewer",
                DisplayName = "Viewer",
                Message = "подсвеченный текст",
                ChatColor = "#FF7F50",
                IsHighlighted = true,
            },
            TestContext.Current.CancellationToken
        );

        overlay.ClientsMock.Verify(
            c => c.Highlite(It.Is<HighliteEvent>(e => e.Id == "message-1")),
            Times.Once
        );

        HighliteEvent? sent = null;
        overlay
            .ClientsMock.Invocations.Where(i =>
                i.Method.Name == nameof(MARS.Alerts.Models.Overlay.IAlertsHub.Highlite)
            )
            .ToList()
            .ForEach(i => sent = i.Arguments[0] as HighliteEvent);

        Assert.NotNull(sent);
        Assert.Equal("#FF7F50", sent!.Color);
        Assert.NotNull(sent.Message);
        Assert.Equal("Viewer", sent.Message!.DisplayName);
        Assert.Equal("подсвеченный текст", sent.Message.Message);
    }

    [Fact]
    public async Task HighlightedChatMessageListener_IgnoresOrdinaryMessage()
    {
        var overlay = new TestOverlayHub();
        var listener = CreateListener(overlay, rickRollChance: "0");

        await listener.Handle(
            new ChatEventMessageEvent
            {
                Id = "message-2",
                UserId = "123456789",
                UserName = "viewer",
                Message = "обычное сообщение",
                IsHighlighted = false,
            },
            TestContext.Current.CancellationToken
        );

        overlay.ClientsMock.Verify(
            c => c.Highlite(It.IsAny<HighliteEvent>()),
            Times.Never
        );
    }

    [Fact]
    public async Task HighlightedChatMessageListener_UsesWhiteForEmptyColor()
    {
        var overlay = new TestOverlayHub();
        var listener = CreateListener(overlay, rickRollChance: "0");

        await listener.Handle(
            new ChatEventMessageEvent
            {
                Id = "message-3",
                UserId = "123456789",
                UserName = "viewer",
                Message = "без цвета",
                ChatColor = null,
                IsHighlighted = true,
            },
            TestContext.Current.CancellationToken
        );

        overlay.ClientsMock.Verify(
            c => c.Highlite(It.Is<HighliteEvent>(e => e.Color == "#ffffff")),
            Times.Once
        );
    }

    [Fact]
    public async Task HighlightedChatMessageListener_RickRollReplacesHighlite()
    {
        var overlay = new TestOverlayHub();
        var listener = CreateListener(overlay, rickRollChance: "1");

        await listener.Handle(
            new ChatEventMessageEvent
            {
                Id = "message-4",
                UserId = "123456789",
                UserName = "viewer",
                Message = "подсвеченный текст",
                IsHighlighted = true,
            },
            TestContext.Current.CancellationToken
        );

        overlay.ClientsMock.Verify(
            c => c.Highlite(It.IsAny<HighliteEvent>()),
            Times.Never
        );
        overlay.ClientsMock.Verify(
            c => c.Alert(It.Is<AlertEvent>(e => e.Media!.Value.MediaInfo.FileInfo.FilePath == "Alerts/rickroll.mp4")),
            Times.Once
        );
    }

    private static HighlightedChatMessageListener CreateListener(
        TestOverlayHub overlay,
        string rickRollChance
    )
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["AppSettings:RickRoll:Chance"] = rickRollChance,
                }
            )
            .Build();

        return new HighlightedChatMessageListener(
            NullLogger<HighlightedChatMessageListener>.Instance,
            overlay.Context,
            new RickRollerService(configuration, overlay.Context)
        );
    }
}
