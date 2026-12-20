using System.Globalization;

namespace MARS.SoundRequest.Application.YouTubeCache;

/// <summary>Настройки кеша YouTube в SoundRequest.</summary>
public sealed class YouTubeCacheOptions
{
    public const string SectionName = "YouTubeCache";

    public const int DefaultDbSizeMb = 4096;
    public const int DefaultRamSizeMb = 1024;
    public const long Megabyte = 1024 * 1024;

    /// <summary>Размер одного массива-чанка и чанка в БД. 8 МиБ.</summary>
    public int ChunkSizeBytes { get; set; } = 8 * 1024 * 1024;

    public int RetryCount { get; set; } = 2;

    /// <summary>Максимальная высота видео, которое прогревается. 0 — без ограничения.</summary>
    public int VideoMaxHeight { get; set; } = 1080;

    /// <summary>Публичный префикс ссылок на кеш.</summary>
    public string PublicPathPrefix { get; set; } = "/api/SoundRequest/cache";

    /// <summary>Каталог для временных файлов загрузки. Пусто — системный temp.</summary>
    public string WorkDirectory { get; set; } = string.Empty;

    /// <summary>Сколько треков очередь держит защищённым окном.</summary>
    public int PersistentWindowTracks { get; set; } = 4;

    /// <summary>Сколько треков окна прогревается в RAM.</summary>
    public int MemoryWindowTracks { get; set; } = 2;

    /// <summary>Лимит постоянного кеша в PostgreSQL, МБ.</summary>
    public string DbSizeMb { get; set; } = DefaultDbSizeMb.ToString(CultureInfo.InvariantCulture);

    /// <summary>Лимит RAM-кеша, МБ.</summary>
    public string RamSizeMb { get; set; } = DefaultRamSizeMb.ToString(CultureInfo.InvariantCulture);

    public long ResolveDbMaxBytes() => ResolveMaxBytes(DbSizeMb, DefaultDbSizeMb);

    public long ResolveRamMaxBytes() => ResolveMaxBytes(RamSizeMb, DefaultRamSizeMb);

    /// <summary>
    /// Предупреждения о некорректных явных лимитах. Пустое значение — штатный
    /// дефолт compose, поэтому warn только для нечисловых/неположительных строк.
    /// </summary>
    public IReadOnlyList<string> GetLimitWarnings()
    {
        var warnings = new List<string>();

        if (!string.IsNullOrWhiteSpace(DbSizeMb) && !TryParseMegabytes(DbSizeMb, out _))
        {
            warnings.Add(
                $"YouTubeCache:DbSizeMb='{DbSizeMb}' некорректно; используется {DefaultDbSizeMb} МБ."
            );
        }

        if (!string.IsNullOrWhiteSpace(RamSizeMb) && !TryParseMegabytes(RamSizeMb, out _))
        {
            warnings.Add(
                $"YouTubeCache:RamSizeMb='{RamSizeMb}' некорректно; используется {DefaultRamSizeMb} МБ."
            );
        }

        return warnings;
    }

    public static long ResolveMaxBytes(string? value, int defaultSizeMb)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultSizeMb * Megabyte;
        }

        return TryParseMegabytes(value, out var megabytes)
            ? megabytes * Megabyte
            : defaultSizeMb * Megabyte;
    }

    public static bool TryParseMegabytes(string? value, out long megabytes)
    {
        megabytes = 0;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (
            !long.TryParse(
                value.Trim(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var parsed
            )
            || parsed <= 0
            || parsed > long.MaxValue / Megabyte
        )
        {
            return false;
        }

        megabytes = parsed;
        return true;
    }
}
