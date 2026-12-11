namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>Порт постановки фонового прогрева в очередь.</summary>
public interface IYouTubeMediaCachePrefetcher
{
    void Enqueue(YouTubeCachePrefetchRequest request);
}
