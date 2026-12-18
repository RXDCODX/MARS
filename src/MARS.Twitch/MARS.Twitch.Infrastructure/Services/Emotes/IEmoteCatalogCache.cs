using MARS.Twitch.Application.Models;

namespace MARS.Twitch.Infrastructure.Services.Emotes;

public interface IEmoteCatalogCache
{
    Task<IReadOnlyList<EmoteCatalogEntry>?> GetCatalogAsync(CancellationToken cancellationToken);

    Task SetCatalogAsync(
        IReadOnlyList<EmoteCatalogEntry> entries,
        CancellationToken cancellationToken
    );

    Task<(byte[] Bytes, string ContentType)?> GetImageAsync(
        string provider,
        string scope,
        string emoteId,
        CancellationToken cancellationToken
    );

    Task SetImageAsync(
        string provider,
        string scope,
        string emoteId,
        byte[] bytes,
        string contentType,
        CancellationToken cancellationToken
    );

    Task SetSevenTvNamesAsync(
        IReadOnlyCollection<string> names,
        CancellationToken cancellationToken
    );
}
