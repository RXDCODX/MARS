namespace MARS.SoundRequest.Application.Models;

/// <summary>Результат поиска YouTube для браузерной формы SoundRequest.</summary>
public class YouTubeSearchResultDto
{
    public string VideoId { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Author { get; set; } = string.Empty;

    public double DurationSeconds { get; set; }

    public string ThumbnailUrl { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;
}
