namespace MARS.Shared.Constants.Discord;

/// <summary>
/// Ограничения меню нативных slash-команд Discord и имена встроенных опций.
/// </summary>
public static class DiscordCommandMenuConstants
{
    public const int MaxCommands = 100;

    public const int MaxCommandLength = 32;

    public const int MaxDescriptionLength = 100;

    public const string PlayCommandName = "play";

    public const string PlayQueryOptionName = "query";

    public const string InputOptionName = "input";

    public const string PlayDescription = "Поиск трека или прямая загрузка по YouTube-ссылке";

    public const string PlayQueryDescription = "Поисковый запрос или ссылка YouTube";

    public const string InputOptionDescription = "Аргументы команды";
}
