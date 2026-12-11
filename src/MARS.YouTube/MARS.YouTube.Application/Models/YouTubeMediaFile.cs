namespace MARS.YouTube.Application.Models;

/// <summary>
/// Готовый к отдаче файл YouTube и его метаданные.
/// </summary>
public sealed record YouTubeMediaFile(
    string FilePath,
    string DirectoryPath,
    string ContentType,
    string VideoId,
    string FormatId,
    string Title
);
