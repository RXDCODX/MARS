using MARS.Shared.Constants.Twitch;

namespace MARS.Shared.Constants.Twitch;

public static class HelloVideoEligibilityConstants
{
    /// <summary>Базовый кулдаун после провала показа.</summary>
    public const int BaseCooldownMinutes = 10;

    /// <summary>Потолок экспоненциального кулдауна.</summary>
    public const int MaxCooldownHours = 6;
}
