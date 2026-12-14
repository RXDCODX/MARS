namespace MARS.Steam.Application.Models;

/// <summary>
/// Presence цели в Steam: приложение и лобби, которые сейчас видит сервис.
/// </summary>
/// <remarks>
/// <c>LobbyId</c> пуст, когда лобби нет или Steam не отдал его (не друг, игра
/// без лобби). Отсутствие записи о цели означает «неизвестно», а не «вышел»:
/// иначе первый тик после старта рассылал бы «лобби закрыто» по всем целям.
/// </remarks>
public sealed record SteamPresence(string SteamId64, int AppId, string? LobbyId);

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
