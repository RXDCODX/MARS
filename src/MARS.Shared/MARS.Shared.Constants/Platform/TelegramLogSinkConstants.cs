using MARS.Shared.Constants.Platform;

namespace MARS.Shared.Constants.Platform;

public static class TelegramLogSinkConstants
{
    /// <summary>
    /// Сервис, который принимает журнал. Он не отправляет журнал сам себе:
    /// иначе его собственные ошибки доставки возвращались бы к нему же.
    /// </summary>
    public const string OwnerServiceName = "MARS.Telegram";
}
