namespace MARS.Twitch.Infrastructure.Services.Emotes;

internal interface IEmoteImageDownloader
{
    Task<DownloadedEmoteImage?> DownloadAsync(
        IReadOnlyList<string> imageUrls,
        CancellationToken cancellationToken
    );
}
