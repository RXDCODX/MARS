using static MARS.Shared.Constants.MediaStorage.MediaStorageOptionsConstants;

namespace MARS.MediaStorage.Application.Storage;

/// <summary>
/// Настройки файлового хранилища.
/// </summary>
public sealed class MediaStorageOptions
{
    /// <summary>
    /// Сколько дней удалённый файл лежит в корзине до безвозвратного удаления.
    /// </summary>
    public int TrashRetentionDays { get; set; } = 30;

    /// <summary>
    /// Включать ли фоновую очистку корзины. По умолчанию включено: иначе
    /// корзина росла бы бесконечно.
    /// </summary>
    public bool EnablePurgeWorker { get; set; } = true;

    /// <summary>
    /// Как часто проверять корзину. По умолчанию раз в сутки.
    /// </summary>
    public int PurgeIntervalMinutes { get; set; } = 60 * 24;

    /// <summary>
    /// Максимальный размер одного загружаемого файла, МБ.
    /// </summary>
    /// <remarks>
    /// По умолчанию 95 МБ — чуть ниже жёсткого лимита GitHub в 100 МБ. Файл
    /// больше лимита нельзя закоммитить и запушить, поэтому принимать его в
    /// хранилище бессмысленно: он лёг бы на диск, а push падал бы навсегда.
    /// </remarks>
    public int MaxUploadSizeMb { get; set; } = 95;

    public long MaxUploadBytes => (long)MaxUploadSizeMb * 1024 * 1024;

    public TimeSpan TrashRetention => TimeSpan.FromDays(TrashRetentionDays);

    /// <summary>
    /// Сколько живёт файл в memory-хранилище после того, как его забрал
    /// последний потребитель. Даёт второму оверлею и перезагрузке страницы
    /// дочитать файл, который иначе удалялся после первого GET.
    /// </summary>
    public int MemoryFileTtlSeconds { get; set; } = 30;

    /// <summary>
    /// Жёсткий предел жизни файла в памяти. Удаляет файлы, которые никто так и
    /// не запросил: например, алерт пришёл при выключенном стриме.
    /// </summary>
    public int MemoryFileMaxAgeMinutes { get; set; } = 10;

    /// <summary>Как часто фоновая очистка проверяет memory-хранилище.</summary>
    public int MemoryCleanupIntervalSeconds { get; set; } = 5;

    public TimeSpan MemoryFileTtl => TimeSpan.FromSeconds(Math.Max(1, MemoryFileTtlSeconds));

    public TimeSpan MemoryFileMaxAge => TimeSpan.FromMinutes(Math.Max(1, MemoryFileMaxAgeMinutes));
}
