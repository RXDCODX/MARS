using MARS.Steam.Application.Models;

namespace MARS.Steam.Application.Ports;

/// <summary>Пересылка приглашений в лобби из ЛС Steam в каналы стримеров.</summary>
public interface ISteamInviteProcessor
{
    Task ProcessAsync(
        IReadOnlyList<SteamIncomingInvite> invites,
        CancellationToken cancellationToken = default
    );
}
