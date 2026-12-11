namespace MARS.MediaStorage.Application.YouTubeCache;

/// <summary>Снимок состояния RAM-кеша для диагностики.</summary>
public sealed record YouTubeCacheStatistics(int EntryCount, long TotalBytes, long BudgetBytes);
