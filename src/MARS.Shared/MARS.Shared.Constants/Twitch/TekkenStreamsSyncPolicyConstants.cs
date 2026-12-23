using MARS.Shared.Constants.Twitch;

namespace MARS.Shared.Constants.Twitch;

public static class TekkenStreamsSyncPolicyConstants
{
    /// <summary>Интервал обновления списка стримов. В монолите — пять минут.</summary>
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);

    /// <summary>Пауза между подключениями: IRC не любит частых входов.</summary>
    public static readonly TimeSpan JoinDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>Категория Tekken в Twitch (Game ID).</summary>
    public const string TekkenGameId = "538054672";

    /// <summary>Язык стримов: только русскоязычные.</summary>
    public const string StreamLanguage = "ru";
}
