using SteamKit2;

namespace MARS.Steam.Infrastructure.Steam;

/// <summary>
/// Собирает данные входа в Steam по refresh token.
/// </summary>
/// <remarks>
/// SteamKit2 3.5.0 требует и имя аккаунта, и токен: с пустым <c>Username</c>
/// <c>LogOn</c> бросает <c>ArgumentException</c> ещё до сети, поэтому вход без
/// сохранённого имени не «подождёт», а не состоится никогда. Проверка вынесена
/// в чистый тип, чтобы отказ проверялся тестом, а не только на живом Steam.
/// </remarks>
public static class SteamLogOnDetailsFactory
{
    /// <summary>
    /// Данные входа либо <c>null</c>, если входа по этим значениям не будет.
    /// </summary>
    public static SteamUser.LogOnDetails? Create(string? accountName, string? refreshToken)
    {
        if (string.IsNullOrWhiteSpace(accountName) || string.IsNullOrWhiteSpace(refreshToken))
        {
            return null;
        }

        return new SteamUser.LogOnDetails
        {
            Username = accountName.Trim(),
            AccessToken = refreshToken,
            ShouldRememberPassword = true,
        };
    }
}
