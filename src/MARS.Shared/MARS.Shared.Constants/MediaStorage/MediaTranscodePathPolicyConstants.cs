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
}
