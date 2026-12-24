using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Infrastructure.Postgres.Data;
using MARS.Telegram.Infrastructure.Postgres.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TL;
using WTelegram;
using static MARS.Shared.Constants.Telegram.WTelegramClientFactoryConstants;

namespace MARS.Telegram.Infrastructure.MTProto.WTelegram;

/// <summary>
/// Клиент WTelegram для бота и пользовательского аккаунта.
/// </summary>
/// <remarks>
/// <para>
/// Обмен идёт по MTProto, а не через Bot API: прямой доступ к
/// <c>api.telegram.org</c> с машины владельца закрыт, и весь трафик заворачивается
/// в настраиваемый прокси. HTTP CONNECT и внешний MTProxy используют один и тот же
/// клиент, но настраиваются разными полями.
/// </para>
/// <para>
/// Сессия хранится в БД, а не в файле рядом с сервисом: контейнер пересоздаётся
/// при каждом обновлении образа, и файловая сессия заставила бы входить заново.
/// Бот и пользователь пишут разные строки.
/// </para>
/// </remarks>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class WTelegramClientFactory : IWTelegramClientFactory
{
    private static readonly object WTelegramLogLock = new();
    private static bool _wtelegramLogConfigured;
    private readonly IOptionsMonitor<TelegramConfiguration> _options;
    private readonly IDbContextFactory<ChatDbContext> _factory;
    private readonly ILogger<WTelegramClientFactory> _logger;

    public WTelegramClientFactory(
        IOptionsMonitor<TelegramConfiguration> options,
        IDbContextFactory<ChatDbContext> factory,
        ILogger<WTelegramClientFactory> logger,
        ILoggerFactory? loggerFactory = null
    )
    {
        _options = options;
        _factory = factory;
        _logger = logger;
        ConfigureWTelegramLog(logger, loggerFactory);
    }

    /// <summary>
    /// Признаки того, что входу нужен код. Их два, и оба взяты с живого запуска:
    /// клиент без кода падает с «You must provide a config value for
    /// verification_code», а неверный код — с «400 PHONE_CODE_INVALID». Только по
    /// первому признаку форма пряталась ровно тогда, когда код был нужен снова.
    /// </summary>
    /// <remarks>
    /// Сравнение по тексту — единственное, чем клиент об этом сообщает: отдельного
    /// типа ошибки у него нет, а трактовать любую ошибку входа как «нужен код»
    /// означало бы показывать форму при недоступном прокси.
    /// </remarks>
    private static readonly string[] CodeRequiredMarkers =
    [
        VerificationCodeKey,
        "PHONE_CODE_INVALID",
        "PHONE_CODE_EXPIRED",
    ];

    private volatile string? _loginCode;
    private volatile string? _lastLoginError;

    /// <inheritdoc />
    public bool AwaitingCode => _lastLoginError is not null && NeedsCode(_lastLoginError);

    /// <inheritdoc />
    public string? LastLoginError => _lastLoginError;

    /// <inheritdoc />
    public void SubmitLoginCode(string code) => _loginCode = code;

    /// <inheritdoc />
    public void NoteLoginFailed(Exception error) => _lastLoginError = error.Message;

    /// <inheritdoc />
    public void NoteLoginSucceeded() => _lastLoginError = null;

    /// <summary>Просит ли вход код подтверждения.</summary>
    private static bool NeedsCode(string error) =>
        CodeRequiredMarkers.Any(marker => error.Contains(marker, StringComparison.Ordinal));

    /// <inheritdoc />
    public TelegramProxyPlan ResolveProxy()
    {
        var telegram = _options.CurrentValue;

        switch (telegram.ProxyMode)
        {
            case TelegramProxyMode.None:
                if (
                    !string.IsNullOrWhiteSpace(telegram.ProxyServer)
                    || !string.IsNullOrWhiteSpace(telegram.ProxySecret)
                    || !string.IsNullOrWhiteSpace(telegram.ProxyUser)
                    || !string.IsNullOrWhiteSpace(telegram.ProxyPassword)
                )
                {
                    _logger.LogWarning(
                        "WTelegram: режим прокси None, но настройки прокси заданы "
                            + "({Server}:{Port}) — они игнорируются. "
                            + "Для использования прокси задайте Telegram__ProxyMode=MTProto/Http "
                            + "или уберите адрес прокси.",
                        string.IsNullOrWhiteSpace(telegram.ProxyServer)
                            ? "<пусто>"
                            : telegram.ProxyServer,
                        telegram.ProxyPort
                    );
                }
                return TelegramProxyPlan.NonePlan("напрямую");

            case TelegramProxyMode.MTProto:
                // Внешний полноценный MTProto-прокси: все три поля обязательны.
                if (string.IsNullOrWhiteSpace(telegram.ProxyServer) || telegram.ProxyPort <= 0)
                {
                    throw new InvalidOperationException(
                        "WTelegram: режим MTProto, но не задан адрес прокси "
                            + "(Telegram__ProxyServer/Telegram__ProxyPort)."
                    );
                }
                var mtSecret = string.IsNullOrWhiteSpace(telegram.ProxySecret)
                    ? null
                    : telegram.ProxySecret.Trim();
                if (string.IsNullOrWhiteSpace(mtSecret))
                {
                    throw new InvalidOperationException(
                        "WTelegram: режим MTProto, прокси "
                            + $"{telegram.ProxyServer}:{telegram.ProxyPort}, но не задан секрет прокси "
                            + "(Telegram__ProxySecret)."
                    );
                }
                return new TelegramProxyPlan(
                    TelegramProxyKind.MTProto,
                    $"tg://proxy?server={telegram.ProxyServer.Trim()}&port={telegram.ProxyPort}&secret={mtSecret}",
                    null,
                    null,
                    null,
                    null,
                    $"{telegram.ProxyServer.Trim()}:{telegram.ProxyPort} (MTProto)"
                );

            case TelegramProxyMode.Http:
                if (string.IsNullOrWhiteSpace(telegram.ProxyServer) || telegram.ProxyPort <= 0)
                {
                    throw new InvalidOperationException(
                        "WTelegram: режим Http, но не задан адрес прокси "
                            + "(Telegram__ProxyServer/Telegram__ProxyPort)."
                    );
                }
                return new TelegramProxyPlan(
                    TelegramProxyKind.Http,
                    null,
                    telegram.ProxyServer.Trim(),
                    telegram.ProxyPort,
                    string.IsNullOrWhiteSpace(telegram.ProxyUser)
                        ? null
                        : telegram.ProxyUser.Trim(),
                    string.IsNullOrWhiteSpace(telegram.ProxyPassword)
                        ? null
                        : telegram.ProxyPassword,
                    $"{telegram.ProxyServer.Trim()}:{telegram.ProxyPort} (HTTP)"
                );

            default:
                throw new InvalidOperationException(
                    "WTelegram: неизвестный режим прокси " + telegram.ProxyMode
                );
        }
    }

    /// <inheritdoc />
    public WTelegramClient Create(Stream sessionStore)
    {
        var config = BuildConfig();
        // Проверка прокси до конструирования клиента: невалидная конфигурация
        // не должна оставлять недиспоузнутый WTelegramClient.
        var plan = ResolveProxy();
        var client = new WTelegramClient(key => config.GetValueOrDefault(key), sessionStore);

        switch (plan.Kind)
        {
            case TelegramProxyKind.MTProto:
                client.MTProxyUrl = plan.MTProxyUrl!;
                _logger.LogInformation(
                    "WTelegram: клиент собран через MTProto-прокси {Proxy}",
                    plan.Description
                );
                break;

            case TelegramProxyKind.Http:
                client.TcpHandler = (host, port) =>
                    new TelegramHttpProxyConnector(
                        plan.HttpHost!,
                        plan.HttpPort!.Value,
                        plan.HttpUser,
                        plan.HttpPassword,
                        _logger
                    ).ConnectAsync(host, port);
                _logger.LogInformation(
                    "WTelegram: клиент собран через HTTP-прокси {Proxy}",
                    plan.Description
                );
                break;

            default:
                _logger.LogInformation("WTelegram: прокси не задан, клиент идёт напрямую");
                break;
        }

        return client;
    }

    /// <inheritdoc />
    public async Task<WTelegramClient> LoginAsBotAsync(
        string botToken,
        CancellationToken cancellationToken
    ) => await LoginAsBotAsync(botToken, cancellationToken, configure: null);

    /// <summary>
    /// Вход бота с возможностью настроить клиент (например, подключить
    /// <c>UpdateManager</c>) <b>до</b> <c>LoginBotIfNeeded</c>: вход инициирует
    /// событие self-User, которое запускает дочитку пропущенных обновлений,
    /// и менеджер должен быть уже подключён к этому моменту.
    /// </summary>
    public async Task<WTelegramClient> LoginAsBotAsync(
        string botToken,
        CancellationToken cancellationToken,
        Action<WTelegramClient>? configure
    )
    {
        var session = NewSession(BotSessionName);
        var client = await LoginAttempt.RunAsync(
            Create(session),
            session,
            async loginClient =>
            {
                configure?.Invoke(loginClient);
                await loginClient.LoginBotIfNeeded(botToken);
            }
        );

        _logger.LogInformation("WTelegram: бот авторизован как @{Username}", Username(client.User));

        return client;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Результат попытки запоминается: без кода вход падает с сообщением про
    /// <c>verification_code</c>, и именно по нему веб-страница показывает форму
    /// ввода. Раньше признак ожидания всегда был ложью, и код было некуда вводить.
    /// </remarks>
    public async Task<WTelegramClient> LoginAsUserAsync(CancellationToken cancellationToken)
    {
        var session = NewSession(UserSessionName);
        var client = Create(session);

        try
        {
            await LoginAttempt.RunAsync(
                client,
                session,
                loginClient => loginClient.LoginUserIfNeeded(new CodeSettings())
            );
        }
        catch (Exception e)
        {
            NoteLoginFailed(e);
            throw;
        }

        NoteLoginSucceeded();

        _logger.LogInformation(
            "WTelegram: пользователь авторизован как @{Username}",
            Username(client.User)
        );

        return client;
    }

    /// <summary>
    /// Конфигурация приложения в том виде, как её ждёт клиент.
    /// </summary>
    /// <remarks>
    /// Имена ключей — из библиотеки, и опечатка в них стоит дорого: ключа
    /// <c>verification_code</c> клиент не знает и падает с «You must provide a
    /// config value for verification_code» — то есть требует именно то, чего не
    /// передали, а не то, что опечаталось в коде.
    /// </remarks>
    /// <remarks>
    /// <para>
    /// Пустые необязательные значения не добавляются: клиент сам спросит
    /// недостающее. А вот <c>api_id</c> и <c>api_hash</c> обязательны и без них
    /// клиент не создаётся вовсе — причём падает он внутри библиотеки, сообщением
    /// про «config value», от которого до настройки далеко. Поэтому проверка
    /// здесь: ошибка должна называть ключ, который надо задать.
    /// </para>
    /// <para>
    /// <c>api_hash</c> обязан быть полным — 32 шестнадцатеричных символа, каким
    /// его выдаёт my.telegram.org. Ключ шифрования сессии выводится из него
    /// разбором hex, и обрезанный хеш даёт «Specified key is not a valid size for
    /// this algorithm» внутри конструктора: сообщение про размер ключа AES и про
    /// Telegram не имеет ничего общего.
    /// </para>
    /// </remarks>
    public Dictionary<string, string?> BuildConfig()
    {
        var config = new Dictionary<string, string?>();
        var telegram = _options.CurrentValue;
        var missing = new List<string>();

        if (string.IsNullOrWhiteSpace(telegram.ApiId))
        {
            missing.Add("Telegram__ApiId");
        }
        else
        {
            config["api_id"] = telegram.ApiId;
        }

        if (string.IsNullOrWhiteSpace(telegram.ApiHash))
        {
            missing.Add("Telegram__ApiHash");
        }
        else
        {
            config["api_hash"] = telegram.ApiHash;
        }

        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                "WTelegram: не заданы учётные данные приложения "
                    + string.Join(", ", missing)
                    + " (my.telegram.org → приложение). Без них клиент не создастся."
            );
        }

        if (!string.IsNullOrWhiteSpace(telegram.PhoneNumber))
        {
            config["phone_number"] = telegram.PhoneNumber;
        }

        if (!string.IsNullOrWhiteSpace(telegram.Password))
        {
            config["password"] = telegram.Password;
        }

        // Код подтверждения нужен только при первом входе: пока сессии нет, Telegram
        // присылает код в приложение, и без него вход не состоится. Дальше клиент
        // входит сам по сохранённой сессии.
        //
        // Присланный с веб-страницы код главнее значения из конфигурации: страница
        // и есть способ прислать свежий код, и она обязана перебивать устаревший.
        var code = _loginCode ?? telegram.LoginCode;

        if (!string.IsNullOrWhiteSpace(code))
        {
            config[VerificationCodeKey] = code;
        }

        return config;
    }

    /// <summary>
    /// Имя пользователя для журнала: у аккаунта набор имён, а не одно поле, и
    /// пустое имя в логе выглядело бы как «авторизовался неизвестно кем».
    /// </summary>
    private static string? Username(TL.User? user)
    {
        var names = user?.ActiveUsernames;

        return names is null ? null : string.Join(", ", names);
    }

    private static void ConfigureWTelegramLog(ILogger? logger, ILoggerFactory? factory)
    {
        if (logger is null && factory is null)
        {
            return;
        }

        lock (WTelegramLogLock)
        {
            // Helpers.Log у WTelegram непустой по умолчанию (пишет в консоль),
            // поэтому проверять его на null бессмысленно: нужен собственный
            // признак, что наш обработчик уже установлен.
            if (_wtelegramLogConfigured)
            {
                return;
            }

            var wLogger = factory?.CreateLogger("WTelegram") ?? logger!;
            Helpers.Log = (severity, message) =>
            {
                var level = WTelegramLogSanitizer.MapSeverity(severity);
                var sanitized = WTelegramLogSanitizer.Redact(message);

                if (level == LogLevel.Critical)
                {
                    wLogger.LogCritical("{Message}", sanitized);
                }
                else
                {
                    wLogger.Log(level, "{Message}", sanitized);
                }
            };
            _wtelegramLogConfigured = true;
        }
    }

    private WTelegramDbSessionStore NewSession(string name) => new(_factory, name, _logger);
}
