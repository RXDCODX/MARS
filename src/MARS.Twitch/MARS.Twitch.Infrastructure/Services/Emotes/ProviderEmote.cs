namespace MARS.Twitch.Infrastructure.Services.Emotes;

internal sealed record ProviderEmote(
    string Provider,
    string Scope,
    string EmoteId,
    string Name,
    int Flags,
    bool Animated,
    bool ZeroWidth,
    int? Width,
    int? Height,
    IReadOnlyList<string> ImageUrls
);

internal sealed record DownloadedEmoteImage(byte[] Bytes, string ContentType);

internal interface IEmoteImageDownloader
{
    Task<DownloadedEmoteImage?> DownloadAsync(
        IReadOnlyList<string> imageUrls,
        CancellationToken cancellationToken
    );
}

internal interface IEmoteProviderClient
{
    string Provider { get; }

    Task<IReadOnlyList<ProviderEmote>> FetchAsync(CancellationToken cancellationToken);
}
