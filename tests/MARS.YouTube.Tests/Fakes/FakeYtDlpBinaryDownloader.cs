using MARS.YouTube.Infrastructure.YtDlp.Binaries;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class FakeYtDlpBinaryDownloader : IYtDlpBinaryDownloader
{
    public int Calls { get; private set; }

    public Exception? Failure { get; set; }

    public string Content { get; set; } = "#!/bin/sh\necho fake-yt-dlp\n";

    public Task DownloadAsync(
        Uri source,
        string destinationPath,
        CancellationToken cancellationToken
    )
    {
        Calls++;

        if (Failure is not null)
        {
            return Task.FromException(Failure);
        }

        var directory = Path.GetDirectoryName(destinationPath);

        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        return File.WriteAllTextAsync(destinationPath, Content, cancellationToken);
    }
}
