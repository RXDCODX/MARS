namespace MARS.YouTube.Infrastructure.YtDlp.Configuration;

/// <summary>
/// Настройки секции <c>YouTube</c>.
/// </summary>
public sealed class YouTubeOptions
{
    public const string SectionName = "YouTube";

    /// <summary>Каталог бинаря: <c>versions/</c>, <c>current</c> и <c>plugins/</c>.</summary>
    public string BinaryDirectory { get; set; } = "/app/yt-dlp";

    /// <summary>Каталог временных скачиваний.</summary>
    public string WorkDirectory { get; set; } = "/tmp/mars-ytdlp";

    /// <summary>Прокси для yt-dlp. Пусто — без прокси.</summary>
    public string ProxyUrl { get; set; } = string.Empty;

    /// <summary>Файл cookies Netscape. Пусто — без cookies.</summary>
    public string CookiesFile { get; set; } = string.Empty;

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

    public TimeSpan MetadataTimeout => TimeSpan.FromSeconds(Math.Max(1, MetadataTimeoutSeconds));

    public TimeSpan DownloadTimeout => TimeSpan.FromMinutes(Math.Max(1, DownloadTimeoutMinutes));

    public TimeSpan UpdateInterval => TimeSpan.FromHours(Math.Max(1, UpdateIntervalHours));

    public int EffectiveMaxConcurrentDownloads => Math.Max(1, MaxConcurrentDownloads);

    public bool HasProxy => !string.IsNullOrWhiteSpace(ProxyUrl);

    public bool HasCookies => !string.IsNullOrWhiteSpace(CookiesFile);

    public bool HasPoTokenProvider => !string.IsNullOrWhiteSpace(PoTokenProviderUrl);

    public bool HasPoTokenPluginUrl => !string.IsNullOrWhiteSpace(PoTokenPluginUrl);

    public bool HasYandexMusicPluginUrl => !string.IsNullOrWhiteSpace(YandexMusicPluginUrl);
}
