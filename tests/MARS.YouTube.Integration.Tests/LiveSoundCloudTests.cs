using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Constants.Platform;
using MARS.TestKit.Hosting;
using MARS.TestKit.Live;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.YouTube.Integration.Tests;

/// <summary>
/// Живая проверка SoundCloud через настоящий MARS.YouTube и yt-dlp.
/// Сеть и GitHub обязательны; при их недоступности тест останавливается Skip
/// с конкретной причиной.
/// </summary>
public sealed class LiveSoundCloudTests
{
    private const string ApiKey = "integration-test-key";
    private const string TrackUrl = "https://soundcloud.com/forss/flickermood";

    [Fact]
    public async Task HostResolvesAndDownloadsRealSoundCloudAudio()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var networkError = await LiveDependencies.CheckHttpReachableAsync(
            "https://soundcloud.com/",
            cancellationToken
        );
        if (networkError is not null)
        {
            Assert.Skip($"SoundCloud network is unavailable: {networkError}");
        }

        var (binaryDirectory, binaryError) = await LiveDependencies.EnsureYtDlpBinaryAsync(
            cancellationToken
        );
        if (binaryDirectory is null)
        {
            Assert.Skip(binaryError ?? "yt-dlp binary is unavailable.");
        }

        var workDirectory = Path.Combine(
            Path.GetTempPath(),
            "mars-youtube-soundcloud-" + Guid.NewGuid().ToString("N")
        );
        var outputDirectory = Path.Combine(
            Path.GetTempPath(),
            "mars-soundcloud-audio-" + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(workDirectory);
        Directory.CreateDirectory(outputDirectory);

        try
        {
            await using var scenario = await ServiceHostScenario.StartAsync(
                "src/MARS.YouTube/MARS.YouTube.Host/MARS.YouTube.Host.csproj",
                usesDatabase: false,
                connectionName: null,
                usesRabbitMq: false,
                extraArguments:
                [
                    $"--YouTube:BinaryDirectory={binaryDirectory}",
                    $"--YouTube:WorkDirectory={workDirectory}",
                    "--YouTube:UpdateIntervalHours=24",
                    $"--ServiceAuth:ApiKey={ApiKey}",
                ],
                cancellationToken: cancellationToken
            );

            using var provider = BuildClientProvider(scenario.BaseAddress);
            var mediaApi = provider.GetRequiredService<IYtDlpMediaApi>();

            var media = await mediaApi.ResolveAsync(TrackUrl, cancellationToken);
            Assert.NotNull(media);
            Assert.False(string.IsNullOrWhiteSpace(media!.Id));
            Assert.Contains("Flickermood", media.Title, StringComparison.OrdinalIgnoreCase);
            Assert.True(media.Duration is { TotalSeconds: > 180 and < 260 });
            Assert.False(string.IsNullOrWhiteSpace(media.ThumbnailUrl));
            Assert.Contains("soundcloud", media.Url, StringComparison.OrdinalIgnoreCase);

            var audioPath = Path.Combine(outputDirectory, "track.m4a");
            var downloaded = await mediaApi.DownloadAudioAsync(
                TrackUrl,
                audioPath,
                cancellationToken
            );

            Assert.True(File.Exists(audioPath));
            var bytes = await File.ReadAllBytesAsync(audioPath, cancellationToken);
            Assert.True(bytes.Length > 100_000, $"Downloaded audio is too small: {bytes.Length}.");
            Assert.Equal("m4a", downloaded.Container);
            Assert.False(string.IsNullOrWhiteSpace(downloaded.FormatId));
            Assert.True(
                IsMp4Container(bytes),
                "Downloaded SoundCloud audio is not an MP4/M4A file."
            );
        }
        finally
        {
            TryDeleteDirectory(workDirectory);
            TryDeleteDirectory(outputDirectory);
        }
    }

    private static ServiceProvider BuildClientProvider(Uri baseAddress)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["YouTube:BaseUrl"] = baseAddress.ToString(),
                    ["YouTube:TimeoutMinutes"] = "5",
                    ["ServiceAuth:ApiKey"] = ApiKey,
                }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.Configure<ServiceAuthOptions>(
            configuration.GetSection(ServiceAuthOptionsConstants.SectionName)
        );
        services.AddYtDlpYouTube();

        return services.BuildServiceProvider();
    }

    private static bool IsMp4Container(byte[] bytes) =>
        bytes.Length >= 12
        && bytes[4] == (byte)'f'
        && bytes[5] == (byte)'t'
        && bytes[6] == (byte)'y'
        && bytes[7] == (byte)'p';

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
            // Временный каталог: best effort.
        }
        catch (UnauthorizedAccessException)
        {
            // Временный каталог: best effort.
        }
    }
}
