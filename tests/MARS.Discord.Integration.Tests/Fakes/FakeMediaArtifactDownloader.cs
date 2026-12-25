using MARS.Platform.Infrastructure.Http.MediaArtifact;

namespace MARS.Discord.Integration.Tests.Fakes;

internal sealed class FakeMediaArtifactDownloader : IMediaArtifactDownloader
{
    public List<(string Url, long MaxBytes)> Calls { get; } = [];

    public Task<Stream> DownloadAsync(
        string url,
        long maxBytes,
        CancellationToken cancellationToken = default
    )
    {
        Calls.Add((url, maxBytes));
        return Task.FromResult<Stream>(
            new MemoryStream(System.Text.Encoding.UTF8.GetBytes("artifact:" + url))
        );
    }
}
