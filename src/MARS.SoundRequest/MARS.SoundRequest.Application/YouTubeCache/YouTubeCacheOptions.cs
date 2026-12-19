namespace MARS.SoundRequest.Application.YouTubeCache;

/// <summary>Настройки кеша YouTube в SoundRequest.</summary>
public sealed class YouTubeCacheOptions
{
    public const string SectionName = "YouTubeCache";

    /// <summary>Размер одного массива-чанка и чанка в БД. 8 МиБ.</summary>
    public int ChunkSizeBytes { get; set; } = 8 * 1024 * 1024;

    public int RetryCount { get; set; } = 2;

    /// <summary>Максимальная высота видео, которое прогревается. 0 — без ограничения.</summary>
    public int VideoMaxHeight { get; set; } = 1080;

    /// <summary>Публичный префикс ссылок на кеш.</summary>
    public string PublicPathPrefix { get; set; } = "/api/SoundRequest/cache";

    /// <summary>Каталог для временных файлов загрузки. Пусто — системный temp.</summary>
    public string WorkDirectory { get; set; } = string.Empty;

    /// <summary>Сколько треков очередь держит в кеше БД: текущий + следующие.</summary>
    public int PersistentWindowTracks { get; set; } = 4;

    /// <summary>Сколько треков держится в RAM: текущий + следующий.</summary>
    public int MemoryWindowTracks { get; set; } = 2;
}
