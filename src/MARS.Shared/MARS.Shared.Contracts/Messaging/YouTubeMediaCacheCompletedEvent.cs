using System.Diagnostics.CodeAnalysis;

namespace MARS.Shared.Contracts.Messaging;

/// <summary>
/// Готовность или окончательный отказ предварительного RAM-кеша YouTube.
/// Публикуется на каждый вид отдельно: <c>audio</c> и <c>video</c>.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class YouTubeMediaCacheCompletedEvent : IMarsEventMessage
{
    public string VideoId { get; set; } = string.Empty;

    /// <summary>Вид медиа: <c>audio</c> или <c>video</c>.</summary>
    public string Kind { get; set; } = string.Empty;

    public bool Succeeded { get; set; }

    /// <summary>Статус вида после завершения: <c>ready</c> или <c>failed</c>.</summary>
    public string Status { get; set; } = string.Empty;

    public string? MediaUrl { get; set; }

    public string? FailureReason { get; set; }

    public DateTimeOffset CompletedAtUtc { get; set; }
}
