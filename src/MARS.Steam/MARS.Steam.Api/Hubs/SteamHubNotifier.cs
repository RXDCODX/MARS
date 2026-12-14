using MARS.Steam.Api.Hubs;
using MARS.Steam.Application.Models;
using MARS.Steam.Application.Ports;
using Microsoft.AspNetCore.SignalR;

namespace MARS.Steam.Api.Hubs;

/// <summary>Дельты состояния через хаб.</summary>
public sealed class SteamHubNotifier(IHubContext<SteamHub, ISteamHubClient> hub)
    : ISteamStateNotifier
{
    public Task TargetStateChangedAsync(
        SteamTargetStateDto state,
        CancellationToken cancellationToken = default
    ) => hub.Clients.All.TargetStateChanged(state).WaitAsync(cancellationToken);

    public Task AccountStatusChangedAsync(
        SteamAccountDto account,
        CancellationToken cancellationToken = default
    ) => hub.Clients.All.AccountStatusChanged(account).WaitAsync(cancellationToken);
}
