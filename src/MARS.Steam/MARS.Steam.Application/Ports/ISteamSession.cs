using MARS.Steam.Application.Models;

namespace MARS.Steam.Application.Ports;

/// <summary>Исход входа в Steam.</summary>
/// <param name="Success">Вход выполнен.</param>
/// <param name="TokenRevoked">
/// Steam отказал именно в токене (отозван, просрочен, сессия заменена). Такой
/// отказ повторять бессмысленно: сервис ждёт нового токена, а не логинится в цикле.
/// </param>
/// <param name="Error">Короткое описание для лога и <c>LastError</c>.</param>
public sealed record SteamLogonResult(bool Success, bool TokenRevoked, string? Error)
{
    public static SteamLogonResult Ok() => new(true, false, null);

    public static SteamLogonResult Revoked(string error) => new(false, true, error);

    public static SteamLogonResult Failed(string error) => new(false, false, error);
}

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

    Task<SteamLogonResult> LogOnAsync(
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

    Task DisconnectAsync();
}
