namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>
/// Настройки предварительного RAM-кеша YouTube.
/// </summary>
public sealed class YouTubeCacheOptions
{
    public const string SectionName = "YouTubeCache";

    /// <summary>
    /// Общий бюджет managed-кучи под кеш. По умолчанию 4 ГиБ.
    /// </summary>
    public long BudgetBytes { get; set; } = 4L * 1024 * 1024 * 1024;

    /// <summary>
    /// Размер одного массива-чанка. 8 МиБ: файл любого размера собирается из
    /// списка массивов, и ни один из них не приближается к лимиту массива в 2 ГБ.
    /// </summary>
    public int ChunkSizeBytes { get; set; } = 8 * 1024 * 1024;

    /// <summary>
    /// Скользящее окно закрепления: обращение к файлу продлевает пин на столько
    /// минут, и закреплённую запись нельзя вытеснить.
    /// </summary>
    public int PinWindowMinutes { get; set; } = 10;

    public int MaxConcurrentPrefetches { get; set; } = 2;

    public int RetryCount { get; set; } = 2;

    /// <summary>Максимальная высота видео, которое прогревается. 0 — без ограничения.</summary>
    public int VideoMaxHeight { get; set; } = 1080;

    /// <summary>
    /// Публичный префикс ссылок на кеш. Относительный путь: origin подставляет
    /// браузер (или gateway).
    /// </summary>
    public string PublicPathPrefix { get; set; } = "/api/MediaStorage/cache";

    /// <summary>
    /// Каталог для временных файлов загрузки. Пусто — системный temp.
    /// </summary>
    public string WorkDirectory { get; set; } = string.Empty;

    public TimeSpan PinWindow => TimeSpan.FromMinutes(Math.Max(0, PinWindowMinutes));
}
