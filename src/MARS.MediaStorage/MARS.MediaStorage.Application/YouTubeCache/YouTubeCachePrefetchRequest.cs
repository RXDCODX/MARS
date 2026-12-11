namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>Запрос фонового прогрева одного ролика.</summary>
public sealed record YouTubeCachePrefetchRequest(
    string VideoId,
    string Url,
    bool WantAudio,
    bool WantVideo
);
