using MARS.Steam.Application.Models;

namespace MARS.Steam.Application.Ports;

/// <summary>
/// Соединение со Steam: вход по refresh token, presence целей и данные лобби.
/// </summary>
/// <remarks>
/// Один экземпляр на процесс: Steam не любит параллельные сессии под одним
/// токеном, а presence осмысленен только для единственного подключения.
/// </remarks>
public interface ISteamSession
{
    bool IsConnected { get; }

    /// <summary>SteamID64 вошедшего аккаунта; <c>null</c> до первого успешного входа.</summary>
    string? SteamId64 { get; }

    /// <summary>Имя аккаунта, под которым выполнен вход; <c>null</c> до него.</summary>
    string? AccountName { get; }

    /// <summary>
    /// Друг ли цель бот-аккаунту. Presence и данные лобби Steam отдаёт только
    /// друзьям, поэтому «не друг» — отдельное наблюдаемое состояние.
    /// </summary>
    bool IsFriend(string steamId64);

    /// <summary>
    /// Кэш presence цели: полный ли снимок пришёл, онлайн ли она и в какой игре.
    /// </summary>
    SteamPresenceSnapshot GetPresenceSnapshot(string steamId64);

    /// <summary>
    /// Последний вход в Steam был выбит входом с того же аккаунта в другом месте
    /// (<c>LoggedInElsewhere</c>/<c>LogonSessionReplaced</c>). Автоматически
    /// переподключаться в этом случае нельзя: стенды будут выбивать друг друга
    /// по кругу.
    /// </summary>
    bool IsSessionReplaced { get; }

    Task<SteamLogonResult> LogOnAsync(
        string? accountName,
        string refreshToken,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Запрашивает rich presence у Steam и отдаёт то, что уже известно о целях.
    /// </summary>
    /// <remarks>
    /// Ответ приходит асинхронно и попадает в кэш; метод возвращает текущий
    /// снимок. Цель, о которой Steam ещё ничего не сказал, в результат не
    /// попадает — обработчик отличает «неизвестно» от «лобби закрыто».
    /// </remarks>
    Task<IReadOnlyList<SteamPresence>> RequestPresenceAsync(
        IReadOnlyCollection<string> steamIds,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Данные лобби лучшим усилием. Сервис не вступает в лобби и не меняет его
    /// состояние — только спрашивает.
    /// </summary>
    Task<SteamLobbyDetails?> GetLobbyDetailsAsync(
        int appId,
        string lobbyId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Забирает накопленные приглашения в лобби из ЛС Steam и очищает очередь.
    /// </summary>
    IReadOnlyList<SteamIncomingInvite> TakePendingInvites();

    /// <summary>
    /// Отправляет запрос в друзья от имени вошедшего аккаунта и ждёт исход от
    /// Steam. Повторный вызов для того же SteamID не шлёт запрос второй раз.
    /// </summary>
    Task<SteamFriendInviteResult> InviteFriendAsync(
        string steamId64,
        CancellationToken cancellationToken = default
    );

    Task DisconnectAsync();
}
