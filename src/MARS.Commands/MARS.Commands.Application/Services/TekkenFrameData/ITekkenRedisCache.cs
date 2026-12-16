namespace MARS.Commands.Application.Services.TekkenFrameData;

public interface ITekkenRedisCache
{
    Task<string?> GetStringAsync(string key, CancellationToken cancellationToken);

    Task SetStringAsync(
        string key,
        string value,
        TimeSpan ttl,
        CancellationToken cancellationToken
    );

    Task<byte[]?> GetBytesAsync(string key, CancellationToken cancellationToken);

    Task SetBytesAsync(string key, byte[] value, TimeSpan ttl, CancellationToken cancellationToken);

    Task RemoveAsync(string key, CancellationToken cancellationToken);
}
