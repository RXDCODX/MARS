using System.Net;
using System.Runtime.InteropServices;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Platform.Infrastructure.YouTube;
using MARS.Shared.Constants.Platform;
using MARS.TestKit.Hosting;
using MARS.YouTube.Infrastructure.YtDlp.Binaries;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.YouTube.Integration.Tests;

/// <summary>
/// Живая проверка MARS.YouTube: настоящий хост, настоящий yt-dlp и реальный
/// YouTube. Сеть и GitHub — обязательные предпосылки; при их недоступности
/// тест останавливается через Skip с конкретной причиной. YouTube также может
/// ответить bot-check на общий IP раннера — это внешняя недоступность, Skip с
/// причиной.
/// </summary>
public sealed class LiveYouTubeTests
{
    private const string ApiKey = "integration-test-key";
    private const string FixedQuery = "Rick Astley Never Gonna Give You Up";
    private const int Limit = 3;

    [Fact]
    public async Task HostSearchesRealYouTubeAndReturnsUsableVideoAndFormats()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await RequireYouTubeNetworkAsync(cancellationToken);
        var binaryDirectory = await EnsureYtDlpBinaryAsync(cancellationToken);
        var workDirectory = Path.Combine(
            Path.GetTempPath(),
            "mars-youtube-work-" + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(workDirectory);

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

            using var anonymous = new HttpClient { BaseAddress = scenario.BaseAddress };
            using var unauthorized = await anonymous.GetAsync(
                $"api/YouTube/search?query={Uri.EscapeDataString("test")}&limit=1",
                cancellationToken
            );
            Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

            using var provider = BuildClientProvider(scenario.BaseAddress);
            var youtube = provider.GetRequiredService<IYouTubeApi>();

            var items = await RunLiveYouTubeAsync(() =>
                youtube.SearchVideosAsync(FixedQuery, Limit, cancellationToken)
            );

            Assert.NotEmpty(items);
            Assert.True(items.Count <= Limit);
            foreach (var item in items)
            {
                Assert.Matches("^[A-Za-z0-9_-]{11}$", item.Id);
                Assert.False(string.IsNullOrWhiteSpace(item.Title), "YouTube title is empty.");
                Assert.False(string.IsNullOrWhiteSpace(item.Author), "YouTube author is empty.");
                Assert.Contains(item.Id, item.Url, StringComparison.Ordinal);
                Assert.Contains("youtube.com", item.Url, StringComparison.OrdinalIgnoreCase);
            }

            var first = items[0];
            var video = await RunLiveYouTubeAsync(() =>
                youtube.GetVideoAsync(first.Id, cancellationToken)
            );
            Assert.NotNull(video);
            Assert.Equal(first.Id, video!.Id);
            Assert.False(string.IsNullOrWhiteSpace(video.Title));
            Assert.False(string.IsNullOrWhiteSpace(video.Author));

            var audioStreams = await RunLiveYouTubeAsync(() =>
                youtube.GetAudioStreamsAsync(first.Id, cancellationToken)
            );
            Assert.NotEmpty(audioStreams);
            Assert.Contains(audioStreams, stream => !string.IsNullOrWhiteSpace(stream.FormatId));
        }
        finally
        {
            if (Directory.Exists(workDirectory))
            {
                Directory.Delete(workDirectory, recursive: true);
            }
        }
    }

    private static async Task<T> RunLiveYouTubeAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (InvalidOperationException exception) when (IsYouTubeBotCheck(exception.Message))
        {
            Assert.Skip(
                $"YouTube requires authentication from this network (bot check): {exception.Message}"
            );
            throw;
        }
    }

    private static bool IsYouTubeBotCheck(string message) =>
        message.Contains("Sign in to confirm", StringComparison.OrdinalIgnoreCase)
        || message.Contains("LOGIN_REQUIRED", StringComparison.OrdinalIgnoreCase)
        || message.Contains("not a bot", StringComparison.OrdinalIgnoreCase);

    private static ServiceProvider BuildClientProvider(Uri baseAddress)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["YouTube:BaseUrl"] = baseAddress.ToString(),
                    ["YouTube:TimeoutMinutes"] = "2",
                    ["ServiceAuth:ApiKey"] = ApiKey,
                }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.Configure<YouTubeClientOptions>(
            configuration.GetSection(YouTubeClientOptionsConstants.SectionName)
        );
        services.Configure<ServiceAuthOptions>(
            configuration.GetSection(ServiceAuthOptionsConstants.SectionName)
        );
        services.AddYtDlpYouTube();

        return services.BuildServiceProvider();
    }

    private static async Task RequireYouTubeNetworkAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            using var response = await client.GetAsync(
                "https://www.youtube.com/",
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken
            );

            if (!response.IsSuccessStatusCode)
            {
                Assert.Skip($"YouTube is unavailable: HTTP {(int)response.StatusCode}.");
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            Assert.Skip($"YouTube network is unavailable: {exception.Message}");
        }
    }

    private static async Task<string> EnsureYtDlpBinaryAsync(CancellationToken cancellationToken)
    {
        var platform =
            OperatingSystem.IsWindows() ? OSPlatform.Windows
            : OperatingSystem.IsMacOS() ? OSPlatform.OSX
            : OSPlatform.Linux;
        var asset = YtDlpBinaryManager.ResolveAssetName(
            platform,
            RuntimeInformation.ProcessArchitecture
        );
        var directory = Path.Combine(
            Path.GetTempPath(),
            "mars-yt-dlp-live",
            $"{asset}-{RuntimeInformation.ProcessArchitecture}"
        );
        Directory.CreateDirectory(directory);
        var current = Path.Combine(directory, "current");

        if (File.Exists(current))
        {
            return directory;
        }

        var uri = new Uri($"https://github.com/yt-dlp/yt-dlp/releases/latest/download/{asset}");
        var incoming = current + ".incoming-" + Guid.NewGuid().ToString("N");

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
            using var response = await client.GetAsync(
                uri,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken
            );

            if (!response.IsSuccessStatusCode)
            {
                Assert.Skip(
                    $"yt-dlp binary is unavailable: GitHub returned HTTP {(int)response.StatusCode} for {asset}."
                );
            }

            await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (
                var target = new FileStream(
                    incoming,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    81920,
                    useAsync: true
                )
            )
            {
                await source.CopyToAsync(target, cancellationToken);
            }

            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(
                    incoming,
                    UnixFileMode.UserRead
                        | UnixFileMode.UserWrite
                        | UnixFileMode.UserExecute
                        | UnixFileMode.GroupRead
                        | UnixFileMode.GroupExecute
                        | UnixFileMode.OtherRead
                        | UnixFileMode.OtherExecute
                );
            }

            File.Move(incoming, current, overwrite: true);
            return directory;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
            when (exception is HttpRequestException or TaskCanceledException or IOException)
        {
            Assert.Skip(
                $"yt-dlp binary could not be downloaded from GitHub ({asset}): {exception.Message}"
            );
            return directory;
        }
        finally
        {
            if (File.Exists(incoming))
            {
                File.Delete(incoming);
            }
        }
    }
}
