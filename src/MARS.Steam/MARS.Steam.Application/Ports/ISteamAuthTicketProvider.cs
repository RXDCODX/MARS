namespace MARS.Steam.Application.Ports;

/// <summary>Выдача Steam auth session ticket для других сервисов MARS.</summary>
public interface ISteamAuthTicketProvider
{
    Task<SteamAuthTicketResult> GetAuthSessionTicketAsync(
        uint appId,
        CancellationToken cancellationToken = default
    );
}
