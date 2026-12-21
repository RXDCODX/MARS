using static MARS.Shared.Constants.YouTube.YouTubeOptionsConstants;

namespace MARS.YouTube.Infrastructure.YtDlp.Configuration;

/// <summary>
/// Настройки секции <c>YouTube</c>.
/// </summary>
public sealed class YouTubeOptions
{
    /// <summary>Каталог бинаря: <c>versions/</c>, <c>current</c> и <c>plugins/</c>.</summary>
    public string BinaryDirectory { get; set; } = "/app/yt-dlp";

    /// <summary>Каталог временных скачиваний.</summary>
    public string WorkDirectory { get; set; } = "/tmp/mars-ytdlp";

    /// <summary>Прокси для yt-dlp. Пусто — без прокси.</summary>
    public string ProxyUrl { get; set; } = string.Empty;

    /// <summary>Файл cookies Netscape. Пусто — без cookies.</summary>
    public string CookiesFile { get; set; } = string.Empty;

    /// <summary>
    /// Каталог tmpfs для активного и временных файлов cookies. Внутри него
    /// сервис создаёт приватный подкаталог с правами только для владельца.
    /// </summary>
    public string CookiesDirectory { get; set; } = "/run/cookies";

    /// <summary>Таймаут живой проверки cookies через yt-dlp.</summary>
    public int CookieProbeTimeoutSeconds { get; set; } = 45;

    /// <summary>Сколько проверок cookies разрешено одновременно.</summary>
    public int CookieProbeMaxConcurrency { get; set; } = 2;

    /// <summary>Стабильное публичное видео для проверки cookies YouTube.</summary>
    public string CookieProbeYouTubeUrl { get; set; } =
        "https://www.youtube.com/watch?v=dQw4w9WgXcQ";

    /// <summary>Трек для проверки cookies Яндекс.Музыки (полный, не preview).</summary>
    public string CookieProbeYandexMusicUrl { get; set; } =
        "https://music.yandex.ru/album/39688866/track/143540328";

    /// <summary>Пауза между попытками подключиться к хранилищу cookies.</summary>
    public int CookieStorageRetrySeconds { get; set; } = 5;

    /// <summary>Интервал плановой сверки состояния управляемых cookies с БД.</summary>
    public int CookieStorageRefreshSeconds { get; set; } = 30;

    /// <summary>Интервал фоновой проверки управляемых cookies.</summary>
    public int CookieVerificationIntervalHours { get; set; } = 6;

    /// <summary>Адрес bgutil-провайдера PO token. Пусто — без extractor-args.</summary>
    public string PoTokenProviderUrl { get; set; } = string.Empty;

    /// <summary>URL zip-архива плагина bgutil-ytdlp-pot-provider.</summary>
    public string PoTokenPluginUrl { get; set; } =
        "https://github.com/Brainicism/bgutil-ytdlp-pot-provider/releases/download/2.0.2/bgutil-ytdlp-pot-provider.zip";

    /// <summary>URL wheel-файла плагина yt-dlp-yandex-music.</summary>
    public string YandexMusicPluginUrl { get; set; } =
        "https://files.pythonhosted.org/packages/9e/af/1edff75471add8103d32a6634eeebe8ec3e3028b88960ab77444d9e43583/yt_dlp_yandex_music-2026.9.24-py3-none-any.whl";

    /// <summary>Интервал фоновой проверки обновлений.</summary>
    public int UpdateIntervalHours { get; set; } = 6;

    /// <summary><c>stable</c>, <c>nightly</c> или <c>master</c>.</summary>
    public string UpdateChannel { get; set; } = "stable";

    /// <summary>Сколько процессов yt-dlp разрешено одновременно.</summary>
    public int MaxConcurrentDownloads { get; set; } = 2;

    /// <summary>Таймаут метаданных, поиска и плейлистов.</summary>
    public int MetadataTimeoutSeconds { get; set; } = 60;

    /// <summary>Таймаут скачивания файла.</summary>
    public int DownloadTimeoutMinutes { get; set; } = 15;

    public string VersionsDirectory => Path.Combine(BinaryDirectory, "versions");

    public string PluginsDirectory => Path.Combine(BinaryDirectory, "yt-dlp-plugins");

    public string CurrentBinaryPath => Path.Combine(BinaryDirectory, "current");

    public string PrivateCookiesDirectory => Path.Combine(CookiesDirectory, "private");

    public string ActiveManagedCookiesFile =>
        Path.Combine(PrivateCookiesDirectory, "active-cookies.txt");

    public TimeSpan MetadataTimeout => TimeSpan.FromSeconds(Math.Max(1, MetadataTimeoutSeconds));

    public TimeSpan CookieProbeTimeout =>
        TimeSpan.FromSeconds(Math.Max(1, CookieProbeTimeoutSeconds));

    public TimeSpan CookieStorageRetryInterval =>
        TimeSpan.FromSeconds(Math.Max(1, CookieStorageRetrySeconds));

    public TimeSpan CookieStorageRefreshInterval =>
        TimeSpan.FromSeconds(Math.Max(1, CookieStorageRefreshSeconds));

    public TimeSpan CookieVerificationInterval =>
        TimeSpan.FromHours(Math.Max(1, CookieVerificationIntervalHours));

    public int EffectiveCookieProbeMaxConcurrency => Math.Max(1, CookieProbeMaxConcurrency);

    public TimeSpan DownloadTimeout => TimeSpan.FromMinutes(Math.Max(1, DownloadTimeoutMinutes));

    public TimeSpan UpdateInterval => TimeSpan.FromHours(Math.Max(1, UpdateIntervalHours));

    public int EffectiveMaxConcurrentDownloads => Math.Max(1, MaxConcurrentDownloads);

    public bool HasProxy => !string.IsNullOrWhiteSpace(ProxyUrl);

    public bool HasCookies => !string.IsNullOrWhiteSpace(CookiesFile);

    public bool HasCookieProbeYouTubeUrl => !string.IsNullOrWhiteSpace(CookieProbeYouTubeUrl);

    public bool HasCookieProbeYandexMusicUrl =>
        !string.IsNullOrWhiteSpace(CookieProbeYandexMusicUrl);

    public bool HasPoTokenProvider => !string.IsNullOrWhiteSpace(PoTokenProviderUrl);

    public bool HasPoTokenPluginUrl => !string.IsNullOrWhiteSpace(PoTokenPluginUrl);

    public bool HasYandexMusicPluginUrl => !string.IsNullOrWhiteSpace(YandexMusicPluginUrl);
}
