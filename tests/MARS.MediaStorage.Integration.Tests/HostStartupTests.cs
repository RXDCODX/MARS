using MARS.TestKit.Hosting;

namespace MARS.MediaStorage.Integration.Tests;

public sealed class HostStartupTests
{
    [Fact]
    public async Task RealHostStartsAndAnswersHealth()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var testRoot = Path.Combine(
            Path.GetTempPath(),
            "mars-mediastorage-test-" + Guid.NewGuid().ToString("N")
        );
        var webRoot = Path.Combine(testRoot, "wwwroot");
        var remote = Path.Combine(testRoot, "remote.git");
        Directory.CreateDirectory(webRoot);
        try
        {
            var git = new GitTestCommandExecutor();
            var initRemote = await git.RunAsync(
                testRoot,
                ["init", "--bare", "--initial-branch=master", remote],
                cancellationToken: cancellationToken
            );
            Assert.True(initRemote.Success, initRemote.StandardError);
            var initWork = await git.RunAsync(
                testRoot,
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

            await using var scenario = await ServiceHostScenario.StartAsync(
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
                ],
                cancellationToken: cancellationToken
            );
            using var http = new HttpClient { BaseAddress = scenario.BaseAddress };

            using var response = await http.GetAsync("health/live", cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            Assert.True(response.IsSuccessStatusCode, body);
            Assert.True(await scenario.IsReadyAsync(cancellationToken), body);
        }
        finally
        {
            if (Directory.Exists(testRoot))
            {
                Directory.Delete(testRoot, recursive: true);
            }
        }
    }
}
