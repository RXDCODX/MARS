using MARS.MediaStorage.Models;

namespace MARS.MediaStorage.Application.Media;

/// <summary>
/// Итог подготовки файла.
/// </summary>
public sealed record MemeMediaPreparationResult(
    MediaInfo? Media,
    TranscodeOutcome? Transcode,
    bool FileExists
)
{
    public bool WasTranscoded => Transcode?.WasTranscoded == true;

    public static MemeMediaPreparationResult Ready(MediaInfo media, TranscodeOutcome? transcode) =>
        new(media, transcode, true);

    public static MemeMediaPreparationResult Missing() => new(null, null, false);
}
