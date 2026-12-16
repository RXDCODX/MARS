namespace MARS.Steam.Application.Ports;

/// <summary>Выдача Steam auth session ticket для других сервисов MARS.</summary>
public interface ISteamAuthTicketProvider
{
    Task<SteamAuthTicketResult> GetAuthSessionTicketAsync(
        uint appId,
        CancellationToken cancellationToken = default
    );
}

public enum SteamAuthTicketStatus
{
    Ok,
    NotConnected,
    NoAccess,
    Failed,
}

public sealed record SteamAuthTicketResult(
    SteamAuthTicketStatus Status,
    string? SteamId64 = null,
    string? TicketHex = null,
    string? Error = null
);
