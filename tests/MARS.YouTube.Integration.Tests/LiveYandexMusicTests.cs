using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Constants.Platform;
using MARS.TestKit.Hosting;
using MARS.TestKit.Live;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.YouTube.Integration.Tests;

/// <summary>
/// Живая проверка Яндекс.Музыки через настоящий MARS.YouTube с yt-dlp и
/// плагином yt-dlp-yandex-music. Сеть, cookies и GitHub обязательны; при их
/// недоступности тест останавливается Skip с конкретной причиной.
/// </summary>
public sealed class LiveYandexMusicTests
{
    private const string ApiKey = "integration-test-key";
    private const string TrackUrl = "https://music.yandex.ru/album/39688866/track/143540328";

    [Fact]
    public async Task HostResolvesAndDownloadsRealYandexMusicAudio()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var networkError = await LiveDependencies.CheckHttpReachableAsync(
            "https://music.yandex.ru/",
            cancellationToken
        );
        if (networkError is not null)
        {
            Assert.Skip($"Yandex Music network is unavailable: {networkError}");
        }

        var (binaryDirectory, binaryError) = await LiveDependencies.EnsureYtDlpBinaryAsync(
            cancellationToken
        );
        if (binaryDirectory is null)
        {
            Assert.Skip(binaryError ?? "yt-dlp binary is unavailable.");
        }

        var cookiesFile = LiveDependencies.GetLiveYtDlpCookiesFile();
        if (cookiesFile is null)
        {
            Assert.Skip(
                "Яндекс.Музыка требует авторизованной сессии: задайте MARS_LIVE_YTDLP_COOKIES_FILE (Netscape cookies с .yandex.ru Session_id)."
            );
        }

        var workDirectory = Path.Combine(
            Path.GetTempPath(),
            "mars-youtube-yandexmusic-" + Guid.NewGuid().ToString("N")
        );
        var outputDirectory = Path.Combine(
            Path.GetTempPath(),
            "mars-yandexmusic-audio-" + Guid.NewGuid().ToString("N")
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
                    $"--YouTube:CookiesFile={cookiesFile}",
                    $"--ServiceAuth:ApiKey={ApiKey}",
                ],
                cancellationToken: cancellationToken
            );

            var pluginError = await LiveDependencies.WaitForYandexMusicPluginAsync(
                binaryDirectory,
                cancellationToken
            );
            if (pluginError is not null)
            {
                Assert.Skip($"Yandex Music plugin is unavailable: {pluginError}");
            }

            using var provider = BuildClientProvider(scenario.BaseAddress);
            var mediaApi = provider.GetRequiredService<IYtDlpMediaApi>();

            var media = await mediaApi.ResolveAsync(TrackUrl, cancellationToken);
            Assert.NotNull(media);
            Assert.False(string.IsNullOrWhiteSpace(media!.Id));
            Assert.Contains("143540328", media.Id, StringComparison.Ordinal);
            Assert.Contains("VIBE COP", media.Title, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("HEALTH", media.Author, StringComparison.OrdinalIgnoreCase);
            Assert.True(media.Duration is { TotalSeconds: > 165 and < 185 });
            Assert.False(string.IsNullOrWhiteSpace(media.ThumbnailUrl));
            Assert.True(
                media.ThumbnailUrl.Contains("music.yandex", StringComparison.OrdinalIgnoreCase)
                    || media.ThumbnailUrl.Contains(
                        "music-avatars",
                        StringComparison.OrdinalIgnoreCase
                    ),
                $"Unexpected Yandex Music thumbnail URL: {media.ThumbnailUrl}"
            );
            Assert.Contains("music.yandex", media.Url, StringComparison.OrdinalIgnoreCase);

            var audioPath = Path.Combine(outputDirectory, "track.mp3");
            var downloaded = await mediaApi.DownloadAudioAsync(
                TrackUrl,
                audioPath,
                cancellationToken
            );

            Assert.True(File.Exists(audioPath));
            var bytes = await File.ReadAllBytesAsync(audioPath, cancellationToken);
            Assert.True(bytes.Length > 100_000, $"Downloaded audio is too small: {bytes.Length}.");
            Assert.Equal("mp3", downloaded.Container);
            Assert.False(string.IsNullOrWhiteSpace(downloaded.FormatId));
            Assert.False(IsMp4Container(bytes), "Downloaded Yandex Music audio is MP4, not MP3.");
            Assert.True(
                IsMp3Audio(bytes),
                "Downloaded Yandex Music audio does not look like an MP3 file."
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

    private static bool IsMp3Audio(byte[] bytes) =>
        (
            bytes.Length >= 3
            && bytes[0] == (byte)'I'
            && bytes[1] == (byte)'D'
            && bytes[2] == (byte)'3'
        ) || (bytes.Length >= 1 && bytes[0] == 0xFF);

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
