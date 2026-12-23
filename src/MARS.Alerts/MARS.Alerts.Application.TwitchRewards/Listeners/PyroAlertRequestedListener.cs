using System.Diagnostics.CodeAnalysis;
using MARS.Alerts.Models.Overlay;
using MARS.Alerts.Presentation.Overlay.Hubs;
using MARS.MediaStorage.Models;
using MARS.Platform.Infrastructure.RabbitMq;
using MARS.Shared.Contracts.Alerts;
using MARS.Shared.Contracts.Messaging;
using Microsoft.AspNetCore.SignalR;

namespace MARS.Alerts.Application.TwitchRewards.Listeners;

/// <summary>
/// Потребитель Wolverine-события <see cref="PyroAlertRequested"/> (публикуется
/// MARS.Telegram): показывает медиа из донатного чата на странице
/// <c>/pyroalerts</c>.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class PyroAlertRequestedListener(IHubContext<AlertsHub, IAlertsHub> hubContext)
    : MarsEventListener<PyroAlertRequested>
{
    protected override async Task HandleCore(PyroAlertRequested message, CancellationToken ct)
    {
        if (message?.Media is null)
        {
            return;
        }

        await hubContext.Clients.All.Alert(new AlertEvent { Media = new MediaDto(message.Media) });
    }
}
