using MARS.Twitch.Infrastructure.Services.Emotes;

namespace MARS.Twitch.Tests.Services;

internal sealed class FakeEmoteImageDownloader : IEmoteImageDownloader
{
    public int Calls { get; private set; }
    public Func<IReadOnlyList<string>, DownloadedEmoteImage?> Handler { get; init; } =
        urls => new DownloadedEmoteImage([1, 2, 3], "image/webp");

    public Task<DownloadedEmoteImage?> DownloadAsync(
        IReadOnlyList<string> imageUrls,
        CancellationToken cancellationToken
    )
    {
        Calls++;
        return Task.FromResult(Handler(imageUrls));
    }
}
