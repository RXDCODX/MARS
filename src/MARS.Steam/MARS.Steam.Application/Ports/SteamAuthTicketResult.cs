namespace MARS.Steam.Application.Ports;

public sealed record SteamAuthTicketResult(
    SteamAuthTicketStatus Status,
    string? SteamId64 = null,
    string? TicketHex = null,
    string? Error = null
);
