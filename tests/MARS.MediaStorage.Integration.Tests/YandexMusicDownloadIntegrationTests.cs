using System.Diagnostics;
using System.Globalization;
using Grpc.Core;
using MARS.MediaStorage.Domain.Entities;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Contracts.MediaStorage;
using MARS.TestKit.Hosting;
using MARS.TestKit.Live;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.MediaStorage.Integration.Tests;

/// <summary>
/// Живая проверка скачивания Яндекс.Музыки в MediaStorage: настоящий yt-dlp
/// с плагином и cookies в MARS.YouTube, настоящий MediaStorage с PostgreSQL/RabbitMQ
/// и реальный gRPC download job до артефакта mp3.
/// </summary>
public sealed class YandexMusicDownloadIntegrationTests
{
    private const string ApiKey = "integration-test-key";
    private const string TrackUrl = "https://music.yandex.ru/album/39688866/track/143540328";
    private const string PlaylistUrl =
        "https://music.yandex.ru/playlists/25c5c17d-5f0b-681a-bce1-e6dc72b8891d";

    [Fact]
    public async Task CreatesYandexMusicDownloadJobAndServesArtifactMp3()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var cookiesFile = LiveDependencies.GetLiveYtDlpCookiesFile();
        if (cookiesFile is null)
        {
            Assert.Skip(
                "Яндекс.Музыка требует авторизованной сессии: задайте MARS_LIVE_YTDLP_COOKIES_FILE (Netscape cookies с .yandex.ru Session_id)."
            );
        }

        await SkipWhenLiveDependencyIsMissingAsync(cancellationToken);

        var (binaryDirectory, binaryError) = await LiveDependencies.EnsureYtDlpBinaryAsync(
            cancellationToken
        );
        if (binaryDirectory is null)
        {
            Assert.Skip(binaryError ?? "yt-dlp binary is unavailable.");
        }

        var root = Path.Combine(
            Path.GetTempPath(),
            "mars-mediastorage-yandexmusic-" + Guid.NewGuid().ToString("N")
        );
        var webRoot = Path.Combine(root, "wwwroot");
        var remote = Path.Combine(root, "remote.git");
        var workDirectory = Path.Combine(root, "youtube-work");
        var cacheRoot = Path.Combine(root, "downloads");
        Directory.CreateDirectory(webRoot);
        Directory.CreateDirectory(workDirectory);
        Directory.CreateDirectory(cacheRoot);

        try
        {
            await InitializeGitRepositoriesAsync(root, webRoot, remote, cancellationToken);

            await using var youtube = await StartYouTubeAsync(
                binaryDirectory!,
                workDirectory,
                cookiesFile,
                cancellationToken
            );
            var pluginError = await LiveDependencies.WaitForYandexMusicPluginAsync(
                binaryDirectory!,
                cancellationToken
            );
            if (pluginError is not null)
            {
                Assert.Skip($"Yandex Music plugin is unavailable: {pluginError}");
            }

            await using var media = await ServiceHostScenario.StartAsync(
                "src/MARS.MediaStorage/MARS.MediaStorage.Host/MARS.MediaStorage.Host.csproj",
                usesDatabase: true,
                connectionName: "MediaStorageDb",
                usesRabbitMq: true,
                extraArguments:
                [
                    "--webroot=" + webRoot,
                    "--MediaGit:Enabled=false",
                    "--MediaGit:RepositoryUrl=" + remote,
                    "--MediaGit:Branch=master",
                    "--MediaGit:RemoteName=origin",
                    $"--YouTube:BaseUrl={youtube.BaseAddress}",
                    "--YouTube:TimeoutMinutes=3",
                    $"--MediaStorage:DownloadJobs:CachePath={cacheRoot}",
                    $"--ServiceAuth:ApiKey={ApiKey}",
                ],
                cancellationToken: cancellationToken
            );

            using var provider = BuildGrpcClientProvider(media.GrpcBaseAddress);
            var grpc = provider.GetRequiredService<IMarsGrpcClient>();
            var created = await grpc.MediaStorage.CreateDownloadJobAsync(
                new CreateDownloadJobRequest
                {
                    Url = TrackUrl,
                    ActorId = "yandexmusic-integration-" + Guid.NewGuid().ToString("N"),
                    Platform = "IntegrationTest",
                    ExecutionId = Guid.NewGuid().ToString("N"),
                    CorrelationId = Guid.NewGuid().ToString("N"),
                },
                cancellationToken
            );

            Assert.Equal("yandexmusic", created.SourceKind);
            Assert.False(string.IsNullOrWhiteSpace(created.JobId));

            var completed = await WaitForCompletedAsync(grpc, created.JobId, cancellationToken);
            Assert.True(
                completed.Status == (int)MediaDownloadJobStatus.Completed,
                completed.FailureReason
            );
            Assert.Equal((int)MediaDownloadArtifactKind.Audio, completed.ArtifactKind);
            Assert.Equal("audio/mpeg", completed.ArtifactMimeType);
            Assert.EndsWith(".mp3", completed.ArtifactFileName, StringComparison.OrdinalIgnoreCase);
            Assert.InRange(completed.ArtifactDurationSeconds, 165, 185);

            using var http = new HttpClient { BaseAddress = media.BaseAddress };
            http.DefaultRequestHeaders.Add("X-Api-Key", ApiKey);
            using var response = await http.GetAsync(
                $"api/MediaDownloadJobs/{completed.JobId}/artifact",
                cancellationToken
            );
            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);

            Assert.True(response.IsSuccessStatusCode, $"Artifact HTTP {(int)response.StatusCode}");
            Assert.Equal("audio/mpeg", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(completed.ArtifactSizeBytes, bytes.Length);
            Assert.True(bytes.Length > 100_000);

            var artifactPath = Path.Combine(root, "downloaded.mp3");
            await File.WriteAllBytesAsync(artifactPath, bytes, cancellationToken);
            var duration = await ProbeValueAsync(
                artifactPath,
                ["-show_entries", "format=duration", "-of", "default=noprint_wrappers=1:nokey=1"],
                cancellationToken
            );
            Assert.InRange(double.Parse(duration.Trim(), CultureInfo.InvariantCulture), 165, 185);
            var codec = await ProbeValueAsync(
                artifactPath,
                [
                    "-select_streams",
                    "a:0",
                    "-show_entries",
                    "stream=codec_name",
                    "-of",
                    "default=noprint_wrappers=1:nokey=1",
                ],
                cancellationToken
            );
            Assert.Equal("mp3", codec.Trim(), ignoreCase: true);

            var playlistError = await Assert.ThrowsAsync<RpcException>(() =>
                grpc.MediaStorage.CreateDownloadJobAsync(
                    new CreateDownloadJobRequest
                    {
                        Url = PlaylistUrl,
                        ActorId = "yandexmusic-playlist-" + Guid.NewGuid().ToString("N"),
                        Platform = "IntegrationTest",
                        ExecutionId = Guid.NewGuid().ToString("N"),
                        CorrelationId = Guid.NewGuid().ToString("N"),
                    },
                    cancellationToken
                )
            );
            Assert.Equal(StatusCode.InvalidArgument, playlistError.Status.StatusCode);
            Assert.Contains(
                "не поддерживается",
                playlistError.Status.Detail,
                StringComparison.Ordinal
            );
        }
        finally
        {
            TryDeleteDirectory(root);
        }
    }

    private static async Task SkipWhenLiveDependencyIsMissingAsync(
        CancellationToken cancellationToken
    )
    {
        var networkError = await LiveDependencies.CheckHttpReachableAsync(
            "https://music.yandex.ru/",
            cancellationToken
        );
        if (networkError is not null)
        {
            Assert.Skip($"Yandex Music network is unavailable: {networkError}");
        }

        foreach (var executable in new[] { "ffmpeg", "ffprobe" })
        {
            var error = await LiveDependencies.CheckExecutableAsync(
                executable,
                "-version",
                cancellationToken
            );
            if (error is not null)
            {
                Assert.Skip(error);
            }
        }
    }

    private static async Task<ServiceHostScenario> StartYouTubeAsync(
        string binaryDirectory,
        string workDirectory,
        string cookiesFile,
        CancellationToken cancellationToken
    ) =>
        await ServiceHostScenario.StartAsync(
            "src/MARS.YouTube/MARS.YouTube.Host/MARS.YouTube.Host.csproj",
            usesDatabase: false,
            connectionName: null,
            usesRabbitMq: false,
            extraArguments:
            [
                $"--YouTube:BinaryDirectory={binaryDirectory}",
                $"--YouTube:WorkDirectory={workDirectory}",
                $"--YouTube:CookiesFile={cookiesFile}",
                "--YouTube:UpdateIntervalHours=24",
                $"--ServiceAuth:ApiKey={ApiKey}",
            ],
            cancellationToken: cancellationToken
        );

    private static ServiceProvider BuildGrpcClientProvider(Uri grpcBaseAddress)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Grpc:Endpoints:MediaStorage"] = grpcBaseAddress.ToString(),
                    ["ServiceAuth:ApiKey"] = ApiKey,
                }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.Configure<GrpcOptions>(configuration.GetSection(GrpcOptionsConstants.SectionName));
        services.Configure<ServiceAuthOptions>(
            configuration.GetSection(ServiceAuthOptionsConstants.SectionName)
        );
        services.AddSingleton<IServiceIdentity>(new ServiceIdentity("IntegrationTest"));
        services.AddMarsGrpcClient();

        return services.BuildServiceProvider();
    }

    private static async Task<DownloadJobResponse> WaitForCompletedAsync(
        IMarsGrpcClient grpc,
        string jobId,
        CancellationToken cancellationToken
    )
    {
        var deadline = DateTime.UtcNow.AddMinutes(3);

        while (DateTime.UtcNow < deadline)
        {
            var job = await grpc.MediaStorage.GetDownloadJobAsync(
                new GetDownloadJobRequest { JobId = jobId },
                cancellationToken
            );

            if (
                job.Status
                is (int)MediaDownloadJobStatus.Completed
                    or (int)MediaDownloadJobStatus.Failed
                    or (int)MediaDownloadJobStatus.Cancelled
            )
            {
                return job;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
        }

        throw new TimeoutException("Yandex Music download job did not finish within 3 minutes.");
    }

    private static async Task InitializeGitRepositoriesAsync(
        string root,
        string webRoot,
        string remote,
        CancellationToken cancellationToken
    )
    {
        var git = new GitTestCommandExecutor();
        var initRemote = await git.RunAsync(
            root,
            ["init", "--bare", "--initial-branch=master", remote],
            cancellationToken: cancellationToken
        );
        Assert.True(initRemote.Success, initRemote.StandardError);

        var initWork = await git.RunAsync(
            root,
            ["init", "--initial-branch=master", webRoot],
            cancellationToken: cancellationToken
        );
        Assert.True(initWork.Success, initWork.StandardError);

        var addRemote = await git.RunAsync(
            webRoot,
            ["remote", "add", "origin", remote],
            cancellationToken: cancellationToken
        );
        Assert.True(addRemote.Success, addRemote.StandardError);
    }

    private static async Task<string> ProbeValueAsync(
        string path,
        IReadOnlyList<string> extraArguments,
        CancellationToken cancellationToken
    )
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "ffprobe",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            },
        };
        process.StartInfo.ArgumentList.Add("-v");
        process.StartInfo.ArgumentList.Add("error");
        foreach (var argument in extraArguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }
        process.StartInfo.ArgumentList.Add(path);

        Assert.True(process.Start());
        var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        Assert.True(
            process.ExitCode == 0,
            $"ffprobe failed: {await process.StandardError.ReadToEndAsync(cancellationToken)}"
        );
        return output;
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (!Directory.Exists(path))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try
                {
                    var attributes = File.GetAttributes(file);
                    if (attributes.HasFlag(FileAttributes.ReadOnly))
                    {
                        File.SetAttributes(file, attributes & ~FileAttributes.ReadOnly);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            Directory.Delete(path, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
