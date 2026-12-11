namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Форматы видео, разделённые на аудио и видео потоки.
/// </summary>
public sealed record YouTubeFormatsDto(
    IReadOnlyList<YouTubeFormatDto> Audio,
    IReadOnlyList<YouTubeFormatDto> Video
);
