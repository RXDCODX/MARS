using System.Diagnostics.CodeAnalysis;

namespace MARS.MediaStorage.Domain.Entities;

/// <summary>
/// Метаданные и состояние предварительной загрузки ролика YouTube в
/// оперативную память процесса MediaStorage.
/// </summary>
/// <remarks>
/// Сам медиафайл живёт только в managed-куче <c>YouTubeMediaCacheStore</c> и
/// исчезает при рестарте. Эта запись — единственный источник статусов и
/// метаданных для gRPC, REST и события готовности.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class YouTubeMediaCacheEntry
{
    /// <summary>Идентификатор ролика YouTube; одновременно первичный ключ.</summary>
    public string VideoId { get; set; } = string.Empty;

    /// <summary>Исходная ссылка, по которой запросили кеш.</summary>
    public string Url { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? Author { get; set; }

    public string? ArtworkUrl { get; set; }

    public double DurationSeconds { get; set; }

    public YouTubeMediaCacheStatus AudioStatus { get; set; } = YouTubeMediaCacheStatus.None;

    public YouTubeMediaCacheStatus VideoStatus { get; set; } = YouTubeMediaCacheStatus.None;

    /// <summary>Размер аудио в памяти в байтах; 0 пока не готово.</summary>
    public long AudioBytes { get; set; }

    /// <summary>Размер видео в памяти в байтах; 0 пока не готово.</summary>
    public long VideoBytes { get; set; }

    public string? AudioFormatId { get; set; }

    public string? VideoFormatId { get; set; }

    /// <summary>
    /// Реальный контейнер скачанного аудио (m4a, webm, opus...). По нему
    /// строятся расширение URL и MIME; null — старый m4a до перезагрузки кеша.
    /// </summary>
    public string? AudioContainer { get; set; }

    /// <summary>Реальный контейнер скачанного видео (mp4, mkv...).</summary>
    public string? VideoContainer { get; set; }

    /// <summary>Причина последнего окончательного отказа, без URL и секретов.</summary>
    public string? FailureReason { get; set; }

    /// <summary>Сколько попыток скачивания уже сделано по обоим видам.</summary>
    public int AttemptCount { get; set; }

    /// <summary>
    /// Версия строки для оптимистической блокировки. Npgsql отдаёт системную
    /// колонку <c>xmin</c>: параллельные обновления одного ролика не должны
    /// затирать свежий статус кеша устаревшим снимком.
    /// </summary>
    public uint Xmin { get; set; }

    /// <summary>
    /// Последнее обращение (запрос или выдача). По нему и <c>PinWindowMinutes</c>
    /// определяется, можно ли вытеснять запись из памяти.
    /// </summary>
    public DateTimeOffset LastAccessUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
