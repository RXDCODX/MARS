using MARS.Shared.Constants.Telegram;

namespace MARS.Shared.Constants.Telegram;

public static class WTelegramClientFactoryConstants
{
    /// <summary>Имя сессии бота: у пользовательского аккаунта своя строка.</summary>
    public const string BotSessionName = "bot";

    /// <summary>Имя сессии пользовательского аккаунта.</summary>
    public const string UserSessionName = "user";

    /// <summary>
    /// Ключ кода подтверждения входа. Именно <c>verification_code</c>: клиент
    /// спрашивает его под этим именем и на <c>code</c> не смотрит.
    /// </summary>
    public const string VerificationCodeKey = "verification_code";
}
