namespace MARS.SoundRequest.Application.Services;

/// <summary>Локальные события завершения загрузки и удаления медиа кеша.</summary>
public sealed class YouTubeCacheRelay
{
    public event Func<YouTubeCacheCompletion, Task>? Completed;

    public event Func<string, Task>? Removed;

    public Task NotifyCompletedAsync(YouTubeCacheCompletion completion) =>
        Completed?.Invoke(completion) ?? Task.CompletedTask;

    public Task NotifyRemovedAsync(string videoId) =>
        Removed?.Invoke(videoId) ?? Task.CompletedTask;
}
