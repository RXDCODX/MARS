namespace MARS.SoundRequest.Application.Models;

/// <summary>Состояние RAM-кеша конкретного видео.</summary>
public class YouTubeCacheStatusDto
{
    public string VideoId { get; set; } = string.Empty;

    /// <summary><c>none|queued|downloading|ready|failed|evicted</c>.</summary>
    public string Status { get; set; } = "none";

    public string MediaUrl { get; set; } = string.Empty;

    /// <summary><c>audio|video</c>, пусто пока кеш не готов.</summary>
    public string MediaKind { get; set; } = string.Empty;

    public string? FailureReason { get; set; }
}
