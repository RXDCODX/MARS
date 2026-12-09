using MARS.Alerts.Application.TwitchRewards.Listeners;
using MARS.MediaStorage.Models;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using Moq;

namespace MARS.Alerts.Tests.Services;

/// <summary>
/// Алерт из донатного чата уходит в ветку <c>Alert</c> хаба: именно её слушает
/// страница <c>/pyroalerts</c>.
/// </summary>
public sealed class PyroAlertRequestedListenerTests
{
    [Fact]
    public async Task MediaIsForwardedToOverlay()
    {
        var hub = new TestOverlayHub();
        var listener = new PyroAlertRequestedListener(hub);

        await listener.Handle(Alert(Media()), CancellationToken.None);

        hub.ClientsMock.Verify(overlay => overlay.Alert(It.IsAny<AlertEvent>()), Times.Once);
    }

    [Fact]
    public async Task EmptyMediaIsSkipped()
    {
        var hub = new TestOverlayHub();
        var listener = new PyroAlertRequestedListener(hub);

        await listener.Handle(Alert(media: null), CancellationToken.None);

        hub.ClientsMock.Verify(overlay => overlay.Alert(It.IsAny<AlertEvent>()), Times.Never);
    }

    private static PyroAlertRequested Alert(MediaInfo? media) =>
        new()
        {
            Media = media!,
            SenderUserId = 42,
            SenderName = "Donor",
            Source = PyroAlertSource.Chat,
        };

    private static MediaInfo Media() =>
        new()
        {
            TextInfo = new MediaTextInfo { Text = "подпись" },
            FileInfo = new MediaFileInfo
            {
                Type = MediaType.Image,
                FilePath = "memory/pyroalerts/file.jpg",
                FileName = "file.jpg",
                Extension = ".jpg",
            },
            PositionInfo = new MediaPositionInfo(),
            MetaInfo = new MediaMetaInfo { DisplayName = "Donor" },
            StylesInfo = new MediaStylesInfo(),
        };
}
