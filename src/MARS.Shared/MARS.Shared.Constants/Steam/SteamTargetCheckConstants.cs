namespace MARS.Shared.Constants.Steam;

/// <summary>Коды и тексты проверки «что мешает получить лобби цели».</summary>
public static class SteamTargetCheckConstants
{
    public const string OkCode = "ok";

    public const string OkMessage = "Ничего не мешает";

    public const string AccountOfflineCode = "account-offline";

    public const string AccountOfflineMessage = "Steam-аккаунт не подключён";

    public const string NotFriendCode = "not-friend";

    public const string NotFriendMessage = "Цель не в друзьях у бота";

    public const string PresenceMissingCode = "presence-missing";

    public const string PresenceMissingMessage = "Steam не присылает данные о цели";

    public const string TargetOfflineCode = "target-offline";

    public const string TargetOfflineMessage = "Цель не в сети или в «Невидимке»";

    public const string UntrackedGameCode = "untracked-game";

    /// <summary>Текст проверки для игры, которой нет в списке цели; <c>{0}</c> — appid.</summary>
    public const string UntrackedGameMessageFormat = "Игра {0} не отслеживается целью";
}
