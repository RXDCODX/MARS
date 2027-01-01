namespace MARS.Steam.Application.Models;

/// <summary>Снимок состояния цели для хаба и <c>GET state</c>.</summary>
public sealed record SteamTargetStateDto(
    long TargetId,
    string SteamId64,
    string StreamerTwitchLogin,
    int? AppId,
    string? LobbyId,
    string Status,
    DateTime UpdatedAtUtc,
    SteamTargetCheckDto Check
);
