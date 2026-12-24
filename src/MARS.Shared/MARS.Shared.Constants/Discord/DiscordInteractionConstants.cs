namespace MARS.Shared.Constants.Discord;

/// <summary>
/// Параметры доставки ответа slash-команды в interaction Discord.
/// </summary>
public static class DiscordInteractionConstants
{
    public static readonly TimeSpan CorrelationLifetime = TimeSpan.FromMinutes(15);

    public const long MaxArtifactBytes = 19L * 1024 * 1024;

    public const string DefaultResponseText = "Готово.";

    public const string PublishFailedText = "Не удалось выполнить команду. Попробуйте позже.";
}
