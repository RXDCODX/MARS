using System.Diagnostics.CodeAnalysis;

namespace MARS.Platform.Infrastructure.YouTube;

/// <summary>
/// Медиа, разрешённое yt-dlp по произвольной поддерживаемой ссылке.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed record YouTubeResolvedMedia(
    string Id,
    string Url,
    string Title,
    string? Author,
    TimeSpan? Duration,
    string? ThumbnailUrl,
    bool IsLive
);
