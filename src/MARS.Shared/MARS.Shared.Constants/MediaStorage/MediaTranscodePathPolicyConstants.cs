using MARS.Shared.Constants.MediaStorage;

namespace MARS.Shared.Constants.MediaStorage;

public static class MediaTranscodePathPolicyConstants
{
    public const string ConvertedFolderName = "_converted";

    public const string ConvertedExtension = ".mp4";

    /// <summary>
    /// Временный каталог перекодирования внутри кэша. Скрытый (начинается с
    /// точки), поэтому частично записанный файл не попадает ни в индекс
    /// хранилища, ни в автокоммит git, ни в файловый браузер.
    /// </summary>
    public const string TempFolderName = ".tmp";

    /// <summary>
    /// Запас сравнения времени: бинд-маунты Docker Desktop (9p/virtiofs)
    /// сохраняют доли секунды у исходника, но теряют их при установке времени
    /// кэша. Без допуска кэш всегда «старше» исходника на несколько сотен
    /// миллисекунд, и файл перекодируется на каждом проходе.
    /// </summary>
    public static readonly TimeSpan CacheWriteTolerance = TimeSpan.FromSeconds(1);
}
