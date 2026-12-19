namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Метаданные медиа, разрешённого yt-dlp по произвольной поддерживаемой ссылке.
/// </summary>
public sealed record YtDlpMediaDto(
    string MediaId,
    string Title,
    string Author,
    double DurationSeconds,
    string? ThumbnailUrl,
    string Url,
    bool IsLive
);
