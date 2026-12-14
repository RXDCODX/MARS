namespace MARS.Steam.Application.Ports;

/// <summary>Исход входа в Steam.</summary>
/// <param name="Success">Вход выполнен.</param>
/// <param name="RequiresReLogin">
/// Повторять вход с этим refresh token смысла нет: Steam отказал в токене
/// (отозван, просрочен, сессия заменена) либо в сохранённой записи нет имени
/// аккаунта. Пока UI не заменит данные, попытки только крутили бы цикл логина.
/// </param>
/// <param name="Error">Короткое описание для лога и <c>LastError</c>.</param>
public sealed record SteamLogonResult(bool Success, bool RequiresReLogin, string? Error)
{
    public static SteamLogonResult Ok() => new(true, false, null);

    public static SteamLogonResult ReLoginRequired(string error) => new(false, true, error);

    public static SteamLogonResult Failed(string error) => new(false, false, error);
}
