namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Распознаёт ошибки yt-dlp о недоступном видео, треке или плейлисте:
/// такие цели не связаны с cookies и не должны повторяться как canary.
/// </summary>
public static class YtDlpFailureClassifier
{
    private static readonly string[] UnavailableMarkers =
    [
        "Video unavailable",
        "This video is unavailable",
        "Private video",
        "This video is private",
        "Video has been removed",
        "This video has been removed",
        "account associated with this video has been terminated",
        "Incomplete YouTube ID",
        "does not exist",
        "not found in page",
        "not available",
        "HTTP Error 404",
        "This video is DRM protected",
        "DRM protected",
        "uploader has not made this sound available",
        "Track unavailable",
        "SoundCloud is not available",
    ];

    public static bool IsUnavailable(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && UnavailableMarkers.Any(marker =>
            value.Contains(marker, StringComparison.OrdinalIgnoreCase)
        );
}
