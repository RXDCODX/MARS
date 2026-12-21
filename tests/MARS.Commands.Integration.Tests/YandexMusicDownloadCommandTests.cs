using System.Diagnostics;
using Grpc.Core;
using MARS.Commands.Application.Services.Entitys;
using MARS.Commands.Application.Services.Entitys.Commands;
using MARS.MediaStorage.Domain.Entities;
using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Extensions;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Contracts.MediaStorage;
using MARS.Shared.Kernel.Observability;
using MARS.TestKit.Hosting;
using MARS.TestKit.Live;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Commands.Integration.Tests;

/// <summary>
/// Живая проверка download_command против настоящего MediaStorage и MARS.YouTube:
/// команда создаёт download job, MediaStorage скачивает трек Яндекс.Музыки через
/// yt-dlp с cookies и отдаёт реальный mp3-артефакт.
/// </summary>
public sealed class YandexMusicDownloadCommandTests
{
    private const string ApiKey = "integration-test-key";
    private const string TrackUrl = "https://music.yandex.ru/album/39688866/track/143540328";

    [Fact]
    public async Task DownloadCommandStartsRealYandexMusicDownloadAndReturnsAudioArtifact()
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
            "mars-commands-yandexmusic-" + Guid.NewGuid().ToString("N")
        );
        var webRoot = Path.Combine(root, "wwwroot");
        var remote = Path.Combine(root, "remote.git");
        var youtubeWork = Path.Combine(root, "youtube-work");
        var cacheRoot = Path.Combine(root, "downloads");
        Directory.CreateDirectory(webRoot);
        Directory.CreateDirectory(youtubeWork);
        Directory.CreateDirectory(cacheRoot);

        try
        {
            await InitializeGitRepositoriesAsync(root, webRoot, remote, cancellationToken);

            await using var youtube = await ServiceHostScenario.StartAsync(
                "src/MARS.YouTube/MARS.YouTube.Host/MARS.YouTube.Host.csproj",
                usesDatabase: false,
                connectionName: null,
                usesRabbitMq: false,
                extraArguments:
                [
                    $"--YouTube:BinaryDirectory={binaryDirectory}",
                    $"--YouTube:WorkDirectory={youtubeWork}",
                    $"--YouTube:CookiesFile={cookiesFile}",
                    "--YouTube:UpdateIntervalHours=24",
                    $"--ServiceAuth:ApiKey={ApiKey}",
                ],
                cancellationToken: cancellationToken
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
            var command = new DownloadCommand(
                grpc,
                new QuietBusinessActivityLogger(),
                NullLogger<DownloadCommand>.Instance
            );

            var result = await command.ExecuteAsync(
                new Dictionary<string, object>
                {
                    ["url"] = TrackUrl,
                    ["userId"] = "yandexmusic-integration-user",
                },
                MARS.Commands.Application.Services.Entitys.Platform.Api,
                cancellationToken
            );

            Assert.True(result.Success, result.Text);
            Assert.Equal(CommandErrorCode.Accepted, result.ErrorCode);
            Assert.False(string.IsNullOrWhiteSpace(result.JobId));
            Assert.Contains("Загрузка аудио", result.Text, StringComparison.Ordinal);

            var completed = await WaitForCompletedAsync(grpc, result.JobId!, cancellationToken);
            Assert.True(
                completed.Status == (int)MediaDownloadJobStatus.Completed,
                completed.FailureReason
            );
            Assert.Equal((int)MediaDownloadArtifactKind.Audio, completed.ArtifactKind);
            Assert.Equal("audio/mpeg", completed.ArtifactMimeType);
            Assert.Equal("yandexmusic", completed.SourceKind);
            Assert.EndsWith(".mp3", completed.ArtifactFileName, StringComparison.OrdinalIgnoreCase);

            using var http = new HttpClient { BaseAddress = media.BaseAddress };
            http.DefaultRequestHeaders.Add("X-Api-Key", ApiKey);
            using var response = await http.GetAsync(
                $"api/MediaDownloadJobs/{completed.JobId}/artifact",
                cancellationToken
            );
            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);

            Assert.True(response.IsSuccessStatusCode, $"Artifact HTTP {(int)response.StatusCode}");
            Assert.True(bytes.Length > 100_000);
            Assert.Equal(completed.ArtifactSizeBytes, bytes.Length);
            Assert.InRange(completed.ArtifactDurationSeconds, 165, 185);
            Assert.Equal("audio/mpeg", response.Content.Headers.ContentType?.MediaType);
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
        var gitRunner = new ProcessGitRunner();
        await gitRunner.RunAsync(
            root,
            ["init", "--bare", "--initial-branch=master", remote],
            cancellationToken
        );
        await gitRunner.RunAsync(
            root,
            ["init", "--initial-branch=master", webRoot],
            cancellationToken
        );
        await gitRunner.RunAsync(webRoot, ["remote", "add", "origin", remote], cancellationToken);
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

    private sealed class QuietBusinessActivityLogger : IBusinessActivityLogger
    {
        public void Log(BusinessActivity activity) { }

        public void Log(BusinessActivity activity, Exception exception) { }
    }

    private sealed class ProcessGitRunner
    {
        public async Task RunAsync(
            string workingDirectory,
            IReadOnlyList<string> arguments,
            CancellationToken cancellationToken
        )
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "git",
                    WorkingDirectory = workingDirectory,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                },
            };

            foreach (var argument in arguments)
            {
                process.StartInfo.ArgumentList.Add(argument);
            }

            process.Start();
            var stderr = await process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            Assert.True(process.ExitCode == 0, stderr);
        }
    }
}
