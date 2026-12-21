using System.Security.Cryptography;
using System.Text;

namespace MARS.MediaStorage.Application.Media;

/// <summary>
/// Политика путей транскодирования.
/// Аудит №13: прежний код писал результат рядом с исходником (foo.mp4 рядом с
/// foo.webm), удалял оригинал и возвращал новый путь. Второй вызов
/// EnsurePlayableAsync(originalPath) находил уже удалённый файл и падал.
/// Теперь оригинал сохраняется, а результат кэшируется в отдельной папке по
/// стабильному ключу, поэтому путь разрешается одинаково при каждом вызове.
/// </summary>
public static class MediaTranscodePathPolicy
{
    private const string ConvertedFolderName = "_converted";
    private const string ConvertedExtension = ".mp4";

    /// <summary>
    /// Временный каталог перекодирования внутри кэша. Скрытый (начинается с
    /// точки), поэтому частично записанный файл не попадает ни в индекс
    /// хранилища, ни в автокоммит git, ни в файловый браузер.
    /// </summary>
    private const string TempFolderName = ".tmp";

    public static string GetTranscodeTempDirectory(string convertedRoot) =>
        Path.Combine(convertedRoot, TempFolderName);

    /// <summary>
    /// Детерминированный путь кэша: одинаковый источник → один и тот же файл,
    /// независимо от времени модификации (время идёт в ключ проверки актуальности).
    /// </summary>
    public static string GetTranscodedCachePath(string sourceFilePath, string convertedRoot)
    {
        var normalized = Path.GetFullPath(sourceFilePath).Replace('\\', '/');
        var hash = Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)))
            .ToLowerInvariant();

        return Path.Combine(convertedRoot, hash + ConvertedExtension);
    }

    /// <summary>
    /// Запас сравнения времени: бинд-маунты Docker Desktop (9p/virtiofs)
    /// сохраняют доли секунды у исходника, но теряют их при установке времени
    /// кэша. Без допуска кэш всегда «старше» исходника на несколько сотен
    /// миллисекунд, и файл перекодируется на каждом проходе.
    /// </summary>
    public static readonly TimeSpan CacheWriteTolerance = TimeSpan.FromSeconds(1);

    public static bool ShouldReuseCache(
        bool cacheExists,
        DateTime cacheWriteUtc,
        DateTime sourceWriteUtc
    )
    {
        return cacheExists && cacheWriteUtc >= sourceWriteUtc.Subtract(CacheWriteTolerance);
    }

    /// <summary>
    /// Путь dev-копии медиа под wwwroot. В Production возвращает null — там
    /// монолит и сервис работают с одним и тем же каталогом.
    /// </summary>
    public static string? GetMirroredWebRootPath(
        string filePath,
        string webRootPath,
        bool isDevelopment
    )
    {
        if (!isDevelopment || string.IsNullOrWhiteSpace(webRootPath))
        {
            return null;
        }

        var normalized = Path.GetFullPath(filePath);
        var fullWebRoot = Path.GetFullPath(webRootPath);

        // Аудит: раньше бралось только имя файла (Path.GetFileName), поэтому
        // «Alerts/random_meme/videos/a.mp4» и «Alerts/zvik/videos/a.mp4» давали
        // один и тот же путь в dev-копии. Сохраняем путь относительно корня.
        if (normalized.StartsWith(fullWebRoot, StringComparison.OrdinalIgnoreCase))
        {
            var relative = Path.GetRelativePath(fullWebRoot, normalized);

            return Path.GetFullPath(Path.Combine(fullWebRoot, relative));
        }

        return Path.Combine(fullWebRoot, Path.GetFileName(normalized));
    }
}
