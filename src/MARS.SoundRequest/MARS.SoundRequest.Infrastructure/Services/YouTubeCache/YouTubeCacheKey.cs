using MARS.SoundRequest.Domain.Entities;

namespace MARS.SoundRequest.Infrastructure.Services.YouTubeCache;

/// <summary>Ключ записи RAM-кеша.</summary>
public readonly record struct YouTubeCacheKey(string VideoId, YouTubeMediaKind Kind);
