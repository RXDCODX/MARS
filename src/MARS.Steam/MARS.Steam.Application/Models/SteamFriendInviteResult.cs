namespace MARS.Steam.Application.Models;

/// <summary>Исход отправки запроса в друзья Steam.</summary>
/// <param name="Success">
/// Запрос отправлен, уже отправлен ранее или цель уже является другом.
/// </param>
/// <param name="Message">Текст исхода для ответа API и журнала.</param>
public sealed record SteamFriendInviteResult(bool Success, string Message)
{
    public static SteamFriendInviteResult Ok(string message) => new(true, message);

    public static SteamFriendInviteResult Failed(string message) => new(false, message);
}
