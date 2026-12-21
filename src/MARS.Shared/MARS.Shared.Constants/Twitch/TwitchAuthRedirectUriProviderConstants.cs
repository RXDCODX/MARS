using MARS.Shared.Constants.Twitch;

namespace MARS.Shared.Constants.Twitch;

public static class TwitchAuthRedirectUriProviderConstants
{
    /// <summary>
    /// Путь обработчика кода авторизации. Совпадение с маршрутом контроллера
    /// проверяется тестом: иначе ссылка снова уведёт туда, где обработчика нет.
    /// </summary>
    public const string CallbackPath = "/api/TwitchAuth/user-auth";
}
