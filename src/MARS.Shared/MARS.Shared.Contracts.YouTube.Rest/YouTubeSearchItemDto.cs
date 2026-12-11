namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Элемент поисковой выдачи или списка видео плейлиста.
/// </summary>
public sealed record YouTubeSearchItemDto(
    string VideoId,
    string Title,
    string Author,
    double DurationSeconds,
    string? ThumbnailUrl,
    string Url
);
