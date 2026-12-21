using MARS.Shared.Constants.Telegram;

namespace MARS.Shared.Constants.Telegram;

public static class TelegramLogRateLimiterConstants
{
    /// <summary>Лимит по умолчанию: пять записей в минуту на сервис.</summary>
    public const int DefaultLimitPerMinute = 5;
}
