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
