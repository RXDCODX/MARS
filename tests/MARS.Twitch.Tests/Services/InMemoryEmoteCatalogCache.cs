using MARS.Twitch.Application.Models;
using MARS.Twitch.Infrastructure.Services.Emotes;

namespace MARS.Twitch.Tests.Services;

internal sealed class InMemoryEmoteCatalogCache : IEmoteCatalogCache
{
    public IReadOnlyList<EmoteCatalogEntry>? Catalog { get; private set; }
    public Dictionary<string, (byte[] Bytes, string ContentType)> Images { get; } =
        new(StringComparer.Ordinal);
    public IReadOnlyList<string> SevenTvNames { get; private set; } = [];

    public Task<IReadOnlyList<EmoteCatalogEntry>?> GetCatalogAsync(
        CancellationToken cancellationToken
    ) => Task.FromResult(Catalog);

    public Task SetCatalogAsync(
        IReadOnlyList<EmoteCatalogEntry> entries,
        CancellationToken cancellationToken
    )
    {
        Catalog = entries.ToList();
        return Task.CompletedTask;
    }

    public Task<(byte[] Bytes, string ContentType)?> GetImageAsync(
        string provider,
        string scope,
        string emoteId,
        CancellationToken cancellationToken
    ) =>
        Task.FromResult(
            Images.TryGetValue(Key(provider, scope, emoteId), out var image)
                ? ((byte[] Bytes, string ContentType)?)image
                : null
        );

    public Task SetImageAsync(
        string provider,
        string scope,
        string emoteId,
        byte[] bytes,
        string contentType,
        CancellationToken cancellationToken
    )
    {
        Images[Key(provider, scope, emoteId)] = (bytes, contentType);
        return Task.CompletedTask;
    }

    public Task SetSevenTvNamesAsync(
        IReadOnlyCollection<string> names,
        CancellationToken cancellationToken
    )
    {
        SevenTvNames = names.ToList();
        return Task.CompletedTask;
    }

    public static string Key(string provider, string scope, string emoteId) =>
        $"{provider}:{scope}:{emoteId}";
}
