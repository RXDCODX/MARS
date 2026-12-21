using MARS.Shared.Constants.Telegram;

namespace MARS.Shared.Constants.Telegram;

public static class WTelegramStandalonePageConstants
{
    /// <summary>Адрес статуса клиента: его опрашивает страница.</summary>
    public const string StatusApiPath = "/api/WTelegram/status";

    /// <summary>Адрес приёма кода подтверждения.</summary>
    public const string CodeApiPath = "/api/WTelegram/verification-code";

    /// <summary>Адрес принудительной переавторизации.</summary>
    public const string ReloginApiPath = "/api/WTelegram/relogin";

    /// <summary>Адрес снимка недавно полученных ботом сообщений.</summary>
    public const string InboxApiPath = "/api/WTelegram/inbox";

    /// <summary>Адрес пассивного статуса MTProto-подключения бота.</summary>
    public const string BotStatusApiPath = "/api/WTelegram/bot-status";

    /// <summary>Адрес активной проверки подключения бота.</summary>
    public const string BotCheckApiPath = "/api/WTelegram/bot-check";

    /// <summary>Адрес отправки сообщения администраторам из страницы.</summary>
    public const string SendMessageApiPath = "/api/WTelegram/send-message";
}
