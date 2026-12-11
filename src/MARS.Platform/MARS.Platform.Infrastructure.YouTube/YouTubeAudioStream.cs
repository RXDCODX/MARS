namespace MARS.Platform.Infrastructure.YouTube;

/// <summary>
/// Аудиопоток видео: <paramref name="FormatId"/> позволяет сервису скачать
/// ровно выбранный формат, контейнер и битрейт нужны для выбора лучшего.
/// </summary>
/// <param name="FormatId">Идентификатор формата yt-dlp; пусто — выбор сервиса.</param>
/// <param name="IsAudioOnly">Аудио без видео предпочтительнее muxed-потока.</param>
public sealed record YouTubeAudioStream(
    string FormatId,
    string Container,
    long BitsPerSecond,
    bool IsAudioOnly
);
