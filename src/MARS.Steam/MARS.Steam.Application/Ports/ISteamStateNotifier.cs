using MARS.Steam.Application.Models;

namespace MARS.Steam.Application.Ports;

/// <summary>Живые обновления для хаба <c>/hubs/steam</c>.</summary>
public interface ISteamStateNotifier
{
    Task TargetStateChangedAsync(
        SteamTargetStateDto state,
        CancellationToken cancellationToken = default
    );

    Task AccountStatusChangedAsync(
        SteamAccountDto account,
        CancellationToken cancellationToken = default
    );
}
