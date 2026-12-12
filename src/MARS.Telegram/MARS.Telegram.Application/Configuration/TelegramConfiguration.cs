namespace MARS.Telegram.Application.Configuration;

public class TelegramConfiguration
{
    public static readonly string TelegramSection = "Telegram";

    /// <summary>
    /// Идентификаторы администраторов, которым сервис шлёт сообщения.
    /// </summary>
    /// <remarks>
    /// Имя свойства — это и есть имя секции в конфигурации: биндер ищет
    /// <c>Telegram:AdminIds</c>, то есть <c>Telegram__AdminIds__0</c> в записи
    /// переменной окружения. Прежнее имя <c>AdminIdsArray</c> ждало секцию
    /// <c>Telegram:AdminIdsArray</c>, а compose передаёт <c>Telegram__AdminIds__0</c>,
    /// и список молча приходил пустым — слать было некому.
    /// </remarks>
    /// <summary>Токен бота. Секрет.</summary>
    public string BotToken { get; set; } = string.Empty;

    /// <summary>
    /// Адрес Bot API, которым публикуется меню команд. Пустое значение означает
    /// <c>https://api.telegram.org</c>; подмена нужна тестам и прокси со своим
    /// адресом.
    /// </summary>
    public string BotApiBaseUrl { get; set; } = string.Empty;

    public long[] AdminIds { get; set; } = [];

    /// <summary>
    /// Чаты, куда уходит журнал сервисов.
    /// </summary>
    /// <remarks>
    /// Отдельный список от <see cref="AdminIds"/>: журнал идёт постоянно и
    /// много, а список администраторов — для адресных сообщений. Смешали бы
    /// их в одном — и поток ошибок вытеснил бы оттуда адресные сообщения.
    ///
    /// Пустой список означает откат на <see cref="AdminIds"/>: журнал нужен
    /// всегда, а отдельный чат завести забывают.
    /// </remarks>
    public long[] LogChatIds { get; set; } = [];

    /// <summary>
    /// Сколько записей журнала одного сервиса проходит за минуту.
    /// </summary>
    /// <remarks>
    /// Лимит считается здесь, а не в отправителях: там видны только свои
    /// записи, и суммарный поток не виден никому. Ноль или отрицательное
    /// значение означает «не ограничивать».
    /// </remarks>
    public int LogRateLimitPerMinute { get; set; } = 5;

    /// <summary>
    /// Идентификатор приложения с my.telegram.org (<c>api_id</c>).
    /// </summary>
    /// <remarks>
    /// Обязателен не только пользовательскому клиенту, но и боту: клиент
    /// авторизуется по MTProto, а не через Bot API. Без него логин не проходит,
    /// и сервис молчит, не получая обновлений.
    /// </remarks>
    public string ApiId { get; set; } = string.Empty;

    /// <summary>Хеш приложения с my.telegram.org (<c>api_hash</c>). Секрет.</summary>
    public string ApiHash { get; set; } = string.Empty;

    /// <summary>
    /// Телефон пользовательского аккаунта. Нужен только клиенту WTelegram: боту
    /// хватает токена. Секрет.
    /// </summary>
    public string PhoneNumber { get; set; } = string.Empty;

    /// <summary>
    /// Пароль двухфакторной аутентификации пользовательского аккаунта. Без него
    /// вход с включённым 2FA не завершится. Секрет.
    /// </summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// Адрес прокси: HTTP CONNECT или внешний MTProto. Внутри compose используется
    /// имя службы, при запуске на хосте — <c>localhost</c>.
    /// </summary>
    /// <remarks>
    /// Прямой доступ к Telegram с машины владельца закрыт, поэтому клиент идёт
    /// в прокси, а тот уже в Telegram. Пустой адрес допустим только в режиме None.
    /// </remarks>
    public string ProxyServer { get; set; } = string.Empty;

    /// <summary>Порт прокси. Задаётся явно для режимов MTProto и Http.</summary>
    public int ProxyPort { get; set; }

    /// <summary>
    /// Код подтверждения входа, который Telegram присылает в приложение при первом
    /// входе нового устройства.
    /// </summary>
    /// <remarks>
    /// Нужен один раз: после того как сессия легла в БД, клиент входит сам. Пока
    /// сессии нет, вход без кода не состоится, и сервис об этом скажет в лог.
    /// Секрет.
    /// </remarks>
    public string LoginCode { get; set; } = string.Empty;

    /// <summary>
    /// Секрет внешнего MTProto-прокси. Используется только в режиме
    /// <see cref="TelegramProxyMode.MTProto"/>.
    /// </summary>
    public string ProxySecret { get; set; } = string.Empty;

    /// <summary>
    /// Каналы, из которых берутся случайные мемы. Пустой список отключает чтение.
    /// </summary>
    public long[] RandomMemChannelIds { get; set; } = [];

    /// <summary>
    /// Секретный донатный чат PyroAlerts. <c>null</c> или пусто отключает приём
    /// медиа из Telegram. Допустима форма Bot API (<c>-100…</c>) и native id.
    /// </summary>
    public long? PyroAlertsChatId { get; set; }

    /// <summary>Сколько алертов один человек может отправить за минуту.</summary>
    public int PyroAlertsPerUserPerMinute { get; set; } = 3;

    /// <summary>Суммарный лимит алертов в минуту по всем отправителям.</summary>
    public int PyroAlertsGlobalPerMinute { get; set; } = 20;

    /// <summary>Максимальный размер файла алерта в мегабайтах.</summary>
    public int PyroAlertsMaxFileMb { get; set; } = 20;

    /// <summary>Как часто сверять состав донатного чата с базой, в минутах.</summary>
    public int PyroAlertsSyncIntervalMinutes { get; set; } = 5;

    /// <summary>
    /// Как часто напоминать в личке не-участнику, что доступа нет. Ограничение
    /// защищает от ответа на каждое сообщение.
    /// </summary>
    public int PyroAlertsDmRefusalThrottleMinutes { get; set; } = 60;

    /// <summary>
    /// Режим подключения к Telegram: через внешний MTProto-прокси, через
    /// HTTP-прокси или напрямую. По умолчанию <see cref="TelegramProxyMode.None"/>.
    /// </summary>
    public TelegramProxyMode ProxyMode { get; set; } = TelegramProxyMode.None;

    /// <summary>
    /// Логин HTTP-прокси (Basic-аутентификация CONNECT-запроса). Секрет.
    /// Используется только в режиме <see cref="TelegramProxyMode.Http"/>.
    /// </summary>
    public string ProxyUser { get; set; } = string.Empty;

    /// <summary>
    /// Пароль HTTP-прокси. Секрет.
    /// </summary>
    public string ProxyPassword { get; set; } = string.Empty;
}
