using MARS.MediaStorage.Models;

namespace MARS.MediaStorage.Application.Media;

/// <summary>
/// Итог подготовки файла к воспроизведению.
/// </summary>
/// <remarks>
/// Раньше вызывающий получал только путь и сравнивал его с исходным, чтобы
/// понять, было ли перекодирование. Такое сравнение ложно срабатывало на
/// переиспользованном кэше: путь кэша тоже отличается от исходника, поэтому
/// отчёт уходил в Telegram на каждом проходе даже без реальной работы.
/// <see cref="WasTranscoded"/> выставляется только когда файл записан в этом
/// вызове, а <see cref="Error"/> отделяет сбой конвертации от «перекод не нужен».
/// </remarks>
public sealed record TranscodeOutcome(
    string SourceFilePath,
    string PlayablePath,
    MediaType MediaType,
    MediaProbeResult SourceProbe,
    bool WasTranscoded,
    bool ReplacedOriginal,
    long? OutputBitrateKbps,
    long? OutputSizeBytes,
    string? Error
)
{
    /// <summary>Файл не требует перекодирования либо не является видео.</summary>
    public static TranscodeOutcome Unchanged(
        string path,
        MediaType mediaType = MediaType.Video,
        MediaProbeResult? probe = null
    ) =>
        new(path, path, mediaType, probe ?? new MediaProbeResult(), false, false, null, null, null);

    /// <summary>Готовая перекодированная версия взята из кэша без новой работы.</summary>
    public static TranscodeOutcome Reused(
        string sourcePath,
        string cachePath,
        MediaProbeResult probe
    ) => new(sourcePath, cachePath, MediaType.Video, probe, false, false, null, null, null);

    /// <summary>Перекодирование выполнено в этом вызове.</summary>
    public static TranscodeOutcome Converted(
        string sourcePath,
        string playablePath,
        MediaProbeResult probe,
        bool replacedOriginal,
        long? outputBitrateKbps,
        long? outputSizeBytes
    ) =>
        new(
            sourcePath,
            playablePath,
            MediaType.Video,
            probe,
            true,
            replacedOriginal,
            outputBitrateKbps,
            outputSizeBytes,
            null
        );

    /// <summary>Конвертация не удалась; исходник остался на месте.</summary>
    public static TranscodeOutcome Failed(
        string sourcePath,
        MediaProbeResult probe,
        string error
    ) => new(sourcePath, sourcePath, MediaType.Video, probe, false, false, null, null, error);
}
