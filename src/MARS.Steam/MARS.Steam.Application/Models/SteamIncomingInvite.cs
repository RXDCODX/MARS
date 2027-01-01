namespace MARS.Steam.Application.Models;

/// <summary>Входящее приглашение в лобби, разобранное из ЛС Steam.</summary>
public sealed record SteamIncomingInvite(
    string SenderSteamId64,
    int AppId,
    string LobbyId,
    string? OwnerSteamId64
);
