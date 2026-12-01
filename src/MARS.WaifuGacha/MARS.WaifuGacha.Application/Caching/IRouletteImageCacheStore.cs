namespace MARS.WaifuGacha.Application.Caching;

public sealed record CachedImage(byte[] Bytes, string ContentType);

public interface IRouletteImageCacheStore
{
    Task<CachedImage?> GetAsync(string url, CancellationToken cancellationToken = default);

    Task SetAsync(
        string url,
        CachedImage image,
        TimeSpan? ttl = null,
        CancellationToken cancellationToken = default
    );
}
