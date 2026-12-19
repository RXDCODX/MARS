using System;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using MARS.MediaStorage.Application.Downloads;
using MARS.MediaStorage.Domain.Entities;
using MARS.Shared.Contracts.MediaStorage;

namespace MARS.MediaStorage.Infrastructure.Media.Downloads;

[ExcludeFromCodeCoverage]
public sealed class MediaDownloadJobService(IMediaDownloadJobRepository repository)
    : IMediaDownloadJobService
{
    public async Task<MediaDownloadJob> CreateAsync(
        CreateDownloadJobRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var url = (request.Url ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new ArgumentException("URL is required.", nameof(request));
        }

        var actorId = request.ActorId ?? string.Empty;
        var now = DateTimeOffset.UtcNow;
        if (
            await repository.CountRecentByActorAsync(actorId, now.AddHours(-1), cancellationToken)
            >= 5
        )
        {
            throw new InvalidOperationException("Слишком много задач загрузки. Попробуйте позже.");
        }

        if (await repository.CountActiveByActorAsync(actorId, cancellationToken) >= 1)
        {
            throw new InvalidOperationException("У вас уже выполняется загрузка.");
        }

        var sourceKind = ResolveSourceKind(url);
        if (
            sourceKind == "soundcloud"
            && url.Contains("/sets/", StringComparison.OrdinalIgnoreCase)
        )
        {
            throw new ArgumentException(
                "Скачивание плейлистов SoundCloud не поддерживается — укажите один трек.",
                nameof(request)
            );
        }

        if (sourceKind == "yandexmusic" && !IsYandexMusicTrackUrl(url))
        {
            throw new ArgumentException(
                "Скачивание плейлистов и альбомов Яндекс.Музыки не поддерживается — укажите один трек.",
                nameof(request)
            );
        }

        var cacheKey = ComputeCacheKey(url);
        var reusable = await repository.FindReusableAsync(cacheKey, now, cancellationToken);
        if (reusable is not null)
        {
            reusable.PendingDeliveryCount++;
            await repository.UpdateAsync(reusable, cancellationToken);
            return reusable;
        }

        var job = new MediaDownloadJob
        {
            Url = url,
            ActorId = actorId,
            Platform = request.Platform ?? string.Empty,
            ExecutionId = request.ExecutionId ?? string.Empty,
            CorrelationId = request.CorrelationId ?? string.Empty,
            Status = MediaDownloadJobStatus.Pending,
            SourceKind = sourceKind,
            Title = url,
            CacheKey = cacheKey,
            PendingDeliveryCount = 1,
        };

        return await repository.AddAsync(job, cancellationToken);
    }

    public Task<MediaDownloadJob?> GetAsync(
        Guid jobId,
        CancellationToken cancellationToken = default
    ) => repository.GetByIdAsync(jobId, cancellationToken);

    public Task<MediaDownloadJob?> GetByShortIdAsync(
        string shortJobId,
        CancellationToken cancellationToken = default
    ) => repository.GetByShortIdAsync(shortJobId, cancellationToken);

    public async Task<MediaDownloadJob?> CancelAsync(
        Guid jobId,
        CancellationToken cancellationToken = default
    )
    {
        var job = await repository.GetByIdAsync(jobId, cancellationToken);
        if (job is null)
        {
            return null;
        }

        if (
            job.Status
            is MediaDownloadJobStatus.Completed
                or MediaDownloadJobStatus.Failed
                or MediaDownloadJobStatus.Cancelled
        )
        {
            return job;
        }

        job.Status = MediaDownloadJobStatus.Cancelled;
        job.CompletedAtUtc = DateTimeOffset.UtcNow;
        await repository.UpdateAsync(job, cancellationToken);
        return job;
    }

    private static string ComputeCacheKey(string url)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(url));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string ResolveSourceKind(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return "unknown";
        }

        var host = Uri.TryCreate(url, UriKind.Absolute, out var parsed)
            ? parsed.Host
            : string.Empty;

        if (
            host.Equals("soundcloud.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".soundcloud.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("snd.sc", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".snd.sc", StringComparison.OrdinalIgnoreCase)
        )
        {
            return "soundcloud";
        }

        if (
            host.Equals("music.yandex.ru", StringComparison.OrdinalIgnoreCase)
            || host.Equals("music.yandex.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("music.yandex.kz", StringComparison.OrdinalIgnoreCase)
            || host.Equals("music.yandex.by", StringComparison.OrdinalIgnoreCase)
            || host.Equals("music.yandex.ua", StringComparison.OrdinalIgnoreCase)
        )
        {
            return "yandexmusic";
        }

        if (
            url.Contains("youtube", StringComparison.OrdinalIgnoreCase)
            || url.Contains("youtu.be", StringComparison.OrdinalIgnoreCase)
        )
        {
            return "youtube";
        }

        return "direct";
    }

    private static bool IsYandexMusicTrackUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.AbsolutePath.Contains("/track/", StringComparison.OrdinalIgnoreCase);
}
