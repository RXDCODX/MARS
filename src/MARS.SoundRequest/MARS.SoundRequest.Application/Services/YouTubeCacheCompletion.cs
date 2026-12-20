using MARS.SoundRequest.Domain.Entities;

namespace MARS.SoundRequest.Application.Services;

/// <summary>Результат загрузки одного вида медиа в кеш.</summary>
public sealed record YouTubeCacheCompletion(
    string VideoId,
    YouTubeMediaKind Kind,
    bool Succeeded,
    string? MediaUrl,
    string? FailureReason,
    bool ReplacesReadyMedia = false
);
