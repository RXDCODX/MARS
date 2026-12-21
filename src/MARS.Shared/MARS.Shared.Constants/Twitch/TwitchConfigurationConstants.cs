using MARS.Shared.Constants.Twitch;

namespace MARS.Shared.Constants.Twitch;

public static class TwitchConfigurationConstants
{
    /// <summary>
    /// Имя секции конфигурации.
    /// </summary>
    /// <remarks>
    /// Именно <c>Twitch</c>: с таким именем секцию задают переменные окружения
    /// файла стенда и читает <c>Program.cs</c> (<c>Twitch:ClientId</c>). Токены
    /// (OAuth чата, AccessToken/RefreshToken) в конфигурации больше не хранятся:
    /// они получаются только через OAuth-флоу самого сервиса.
    /// </remarks>
    public const string SectionName = "Twitch";
}
