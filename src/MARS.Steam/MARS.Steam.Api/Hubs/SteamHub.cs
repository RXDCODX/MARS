using MARS.Steam.Application.Services;
using Microsoft.AspNetCore.SignalR;

namespace MARS.Steam.Api.Hubs;

/// <summary>
/// Хаб состояния Steam. Без сервисного ключа — как <c>/hubs/dashboard</c> в
/// MARS.Admin: подключение из браузера не проходит через Gateway с ключом.
/// </summary>
public class SteamHub(ISteamStatusService statusService) : Hub<ISteamHubClient>
{
    public override async Task OnConnectedAsync()
    {
        await Clients.Caller.Snapshot(
            await statusService.GetSnapshotAsync(Context.ConnectionAborted)
        );
        await base.OnConnectedAsync();
    }
}
