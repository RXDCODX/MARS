namespace MARS.MediaStorage.Domain.Entities;

/// <summary>
/// Состояние одного вида медиа в предварительном RAM-кеше YouTube.
/// </summary>
public enum YouTubeMediaCacheStatus
{
    None = 0,
    Queued = 1,
    Downloading = 2,
    Ready = 3,
    Failed = 4,
    Evicted = 5,
}
