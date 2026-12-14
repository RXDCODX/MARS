namespace MARS.Steam.Application.Models;

/// <summary>
/// Данные лобби, полученные лучшим усилием. <c>null</c> вместо экземпляра
/// означает, что Steam не ответил: сообщение всё равно уходит, поля пустые.
/// </summary>
public sealed record SteamLobbyDetails(
    int MemberCount,
    int MaxMembers,
    string? OwnerSteamId64,
    bool? Joinable
);
