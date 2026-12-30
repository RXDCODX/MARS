using System.Net;
using System.Net.Sockets;
using MARS.OBS.Application.Configuration;
using MARS.OBS.Application.Models;
using MARS.OBS.Infrastructure.Services;
using MARS.OBS.Tests.Support;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace MARS.OBS.Tests.Services;

public class ObsWebSocketServiceTests
{
    [Fact]
    public async Task FreezeCreatesPauseSceneAndImageSourceAndSwitchesToIt()
    {
        await using var server = await FakeObsServer.StartAsync();
        using var temp = new TempDirectory();
        var service = CreateService(server, temp.Path);

        var result = await service.FreezeAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success, result.Error);
        Assert.True(result.IsPaused);
        Assert.True(service.IsConnected);
        Assert.True(service.IsPaused);
        Assert.NotNull(result.ScreenshotPath);
        Assert.StartsWith(
            Path.Combine(temp.Path, "pause-"),
            result.ScreenshotPath,
            StringComparison.OrdinalIgnoreCase
        );
        Assert.EndsWith(".png", result.ScreenshotPath, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(result.ScreenshotPath));

        var save = Assert.Single(
            server.Requests,
            request => request.RequestType == "SaveSourceScreenshot"
        );
        Assert.Equal("Main", save.Data!.Value.GetProperty("sourceName").GetString());
        Assert.Equal(
            result.ScreenshotPath,
            save.Data.Value.GetProperty("imageFilePath").GetString()
        );
        Assert.Equal(80, save.Data.Value.GetProperty("imageCompressionQuality").GetInt32());

        var createScene = Assert.Single(
            server.Requests,
            request => request.RequestType == "CreateScene"
        );
        Assert.Equal("Pause", createScene.Data!.Value.GetProperty("sceneName").GetString());

        var createInput = Assert.Single(
            server.Requests,
            request => request.RequestType == "CreateInput"
        );
        Assert.Equal("Pause", createInput.Data!.Value.GetProperty("sceneName").GetString());
        Assert.Equal(
            "__pause_image__",
            createInput.Data.Value.GetProperty("inputName").GetString()
        );
        Assert.Equal("image_source", createInput.Data.Value.GetProperty("inputKind").GetString());

        var setSettings = Assert.Single(
            server.Requests,
            request => request.RequestType == "SetInputSettings"
        );
        Assert.Equal(
            result.ScreenshotPath,
            setSettings.Data!.Value.GetProperty("inputSettings").GetProperty("file").GetString()
        );

        Assert.Equal("Pause", server.CurrentProgramScene);
    }

    [Fact]
    public async Task FreezeReusesExistingPauseSceneAndInput()
    {
        await using var server = await FakeObsServer.StartAsync();
        using var temp = new TempDirectory();
        server.Scenes.Add("Pause");
        server.InputKinds["__pause_image__"] = "image_source";
        server.InputSettings["__pause_image__"] = new System.Text.Json.Nodes.JsonObject();
        server.SceneItems.Add("__pause_image__");
        var service = CreateService(server, temp.Path);

        var result = await service.FreezeAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success, result.Error);
        Assert.DoesNotContain(server.Requests, request => request.RequestType == "CreateScene");
        Assert.DoesNotContain(server.Requests, request => request.RequestType == "CreateInput");
        Assert.Contains(server.Requests, request => request.RequestType == "SetInputSettings");
    }

    [Fact]
    public async Task RepeatedFreezeKeepsSavedSceneAndDoesNotOverwriteScreenshot()
    {
        await using var server = await FakeObsServer.StartAsync();
        using var temp = new TempDirectory();
        var service = CreateService(server, temp.Path);

        var first = await service.FreezeAsync(TestContext.Current.CancellationToken);
        var savesAfterFirst = server.Requests.Count(request =>
            request.RequestType == "SaveSourceScreenshot"
        );
        var switchesAfterFirst = server.Requests.Count(request =>
            request.RequestType == "SetCurrentProgramScene"
        );

        var second = await service.FreezeAsync(TestContext.Current.CancellationToken);

        Assert.True(first.Success, first.Error);
        Assert.True(second.Success, second.Error);
        Assert.True(second.IsPaused);
        Assert.Equal(first.ScreenshotPath, second.ScreenshotPath);
        Assert.Equal(
            savesAfterFirst,
            server.Requests.Count(request => request.RequestType == "SaveSourceScreenshot")
        );
        Assert.Equal(
            switchesAfterFirst,
            server.Requests.Count(request => request.RequestType == "SetCurrentProgramScene")
        );
    }

    [Fact]
    public async Task UnfreezeRestoresSavedSceneWhenStillOnPause()
    {
        await using var server = await FakeObsServer.StartAsync();
        using var temp = new TempDirectory();
        var service = CreateService(server, temp.Path);

        await service.FreezeAsync(TestContext.Current.CancellationToken);
        var result = await service.UnfreezeAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success, result.Error);
        Assert.False(result.IsPaused);
        Assert.False(service.IsPaused);
        Assert.Equal("Main", server.CurrentProgramScene);
    }

    [Fact]
    public async Task UnfreezeDoesNotSwitchSceneChangedByUser()
    {
        await using var server = await FakeObsServer.StartAsync();
        using var temp = new TempDirectory();
        var service = CreateService(server, temp.Path);

        await service.FreezeAsync(TestContext.Current.CancellationToken);
        server.CurrentProgramScene = "Manual";
        var switchesBefore = server.Requests.Count(request =>
            request.RequestType == "SetCurrentProgramScene"
        );

        var result = await service.UnfreezeAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success, result.Error);
        Assert.False(result.IsPaused);
        Assert.False(service.IsPaused);
        Assert.Equal("Manual", server.CurrentProgramScene);
        Assert.Equal(
            switchesBefore,
            server.Requests.Count(request => request.RequestType == "SetCurrentProgramScene")
        );
    }

    [Fact]
    public async Task UnfreezeWhenNotPausedSucceedsWithoutObsCalls()
    {
        await using var server = await FakeObsServer.StartAsync();
        using var temp = new TempDirectory();
        var service = CreateService(server, temp.Path);

        var result = await service.UnfreezeAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success, result.Error);
        Assert.False(result.IsPaused);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task SwitchToPauseSceneCreatesSceneWhenMissing()
    {
        await using var server = await FakeObsServer.StartAsync();
        using var temp = new TempDirectory();
        var service = CreateService(server, temp.Path);

        var result = await service.SwitchToPauseSceneAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success, result.Error);
        Assert.True(result.IsPaused);
        Assert.Equal("Pause", server.CurrentProgramScene);
        Assert.Contains(server.Requests, request => request.RequestType == "CreateScene");
        Assert.DoesNotContain(
            server.Requests,
            request => request.RequestType == "SaveSourceScreenshot"
        );
    }

    [Fact]
    public async Task SwitchFromPauseSceneRestoresScene()
    {
        await using var server = await FakeObsServer.StartAsync();
        using var temp = new TempDirectory();
        var service = CreateService(server, temp.Path);

        await service.SwitchToPauseSceneAsync(TestContext.Current.CancellationToken);
        var result = await service.SwitchFromPauseSceneAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success, result.Error);
        Assert.False(result.IsPaused);
        Assert.Equal("Main", server.CurrentProgramScene);
    }

    [Fact]
    public async Task ToggleFreezeFrameFreezesAndUnfreezes()
    {
        await using var server = await FakeObsServer.StartAsync();
        using var temp = new TempDirectory();
        var service = CreateService(server, temp.Path);

        var frozen = await service.TogglePauseAsync(
            ObsPauseMode.FreezeFrame,
            TestContext.Current.CancellationToken
        );
        var unfrozen = await service.TogglePauseAsync(
            ObsPauseMode.FreezeFrame,
            TestContext.Current.CancellationToken
        );

        Assert.True(frozen.Success, frozen.Error);
        Assert.True(frozen.IsPaused);
        Assert.NotNull(frozen.ScreenshotPath);
        Assert.True(unfrozen.Success, unfrozen.Error);
        Assert.False(unfrozen.IsPaused);
        Assert.Equal("Main", server.CurrentProgramScene);
    }

    [Fact]
    public async Task TogglePauseSceneSwitchesSceneWithoutScreenshot()
    {
        await using var server = await FakeObsServer.StartAsync();
        using var temp = new TempDirectory();
        var service = CreateService(server, temp.Path);

        var shown = await service.TogglePauseAsync(
            ObsPauseMode.PauseScene,
            TestContext.Current.CancellationToken
        );

        Assert.True(shown.Success, shown.Error);
        Assert.True(shown.IsPaused);
        Assert.Equal("Pause", server.CurrentProgramScene);
        Assert.DoesNotContain(
            server.Requests,
            request => request.RequestType == "SaveSourceScreenshot"
        );

        var hidden = await service.TogglePauseAsync(
            ObsPauseMode.PauseScene,
            TestContext.Current.CancellationToken
        );

        Assert.True(hidden.Success, hidden.Error);
        Assert.False(hidden.IsPaused);
        Assert.Equal("Main", server.CurrentProgramScene);
    }

    [Fact]
    public async Task ConnectAnswersAuthenticationChallenge()
    {
        const string salt = "c2FsdA==";
        const string challenge = "Y2hhbGxlbmdl";
        await using var server = await FakeObsServer.StartAsync("secret", salt, challenge);
        using var temp = new TempDirectory();
        var service = CreateService(server, temp.Path, password: "secret");

        await service.ConnectAsync(TestContext.Current.CancellationToken);

        Assert.True(service.IsConnected);
        var expectedSecret = Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes("secret" + salt)
            )
        );
        var expected = Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(expectedSecret + challenge)
            )
        );
        Assert.Equal(expected, server.ReceivedAuthentication);
        Assert.Null(server.ConnectionException);
    }

    [Fact]
    public async Task ConnectWithWrongPasswordRethrowsFailure()
    {
        await using var server = await FakeObsServer.StartAsync(
            "secret",
            "c2FsdA==",
            "Y2hhbGxlbmdl"
        );
        using var temp = new TempDirectory();
        var service = CreateService(server, temp.Path, password: "wrong");

        await Assert.ThrowsAnyAsync<Exception>(() =>
            service.ConnectAsync(TestContext.Current.CancellationToken)
        );
        Assert.False(service.IsConnected);
    }

    [Fact]
    public async Task ConnectFailureIsRethrownAndDisconnectNeverThrows()
    {
        await using var server = await FakeObsServer.StartAsync();
        var closedPort = GetUnusedPort();
        using var temp = new TempDirectory();
        var config = new ObsConfiguration
        {
            Host = "127.0.0.1",
            Port = closedPort,
            PauseImageHostDirectory = temp.Path,
        };
        var service = CreateService(config);

        await Assert.ThrowsAnyAsync<Exception>(() =>
            service.ConnectAsync(TestContext.Current.CancellationToken)
        );
        Assert.False(service.IsConnected);

        await service.DisconnectAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ScreenshotUsesCurrentProgramByDefaultAndRequestedSourceWhenGiven()
    {
        await using var server = await FakeObsServer.StartAsync();
        using var temp = new TempDirectory();
        var service = CreateService(server, temp.Path);

        var defaultShot = await service.ScreenshotAsync(
            null,
            TestContext.Current.CancellationToken
        );
        var namedShot = await service.ScreenshotAsync(
            "Микрофон",
            TestContext.Current.CancellationToken
        );

        var saves = server
            .Requests.Where(request => request.RequestType == "SaveSourceScreenshot")
            .ToArray();
        Assert.Equal(2, saves.Length);
        Assert.Equal("Main", saves[0].Data!.Value.GetProperty("sourceName").GetString());
        Assert.Equal("Микрофон", saves[1].Data!.Value.GetProperty("sourceName").GetString());
        Assert.StartsWith(
            Path.Combine(temp.Path, "screenshot-"),
            defaultShot,
            StringComparison.OrdinalIgnoreCase
        );
        Assert.StartsWith(
            Path.Combine(temp.Path, "screenshot-"),
            namedShot,
            StringComparison.OrdinalIgnoreCase
        );
        Assert.NotEqual(defaultShot, namedShot);
        Assert.True(File.Exists(defaultShot));
        Assert.True(File.Exists(namedShot));
    }

    [Fact]
    public async Task ObsErrorBecomesFailedPauseResultAndIsLogged()
    {
        await using var server = await FakeObsServer.StartAsync();
        server.FailRequestTypes.Add("SaveSourceScreenshot");
        using var temp = new TempDirectory();
        var activity = new Mock<IBusinessActivityLogger>();
        var service = CreateService(server, temp.Path, businessActivity: activity.Object);

        var result = await service.FreezeAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Contains("injected failure", result.Error);
        Assert.False(service.IsPaused);
        activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(item =>
                        item.Action == "frozen"
                        && item.Outcome == BusinessActivityOutcome.Failed
                        && item.Level == BusinessActivityLevel.Error
                    ),
                    It.IsAny<Exception>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task SuccessfulPauseTransitionsAreLogged()
    {
        await using var server = await FakeObsServer.StartAsync();
        using var temp = new TempDirectory();
        var activity = new Mock<IBusinessActivityLogger>();
        var service = CreateService(server, temp.Path, businessActivity: activity.Object);

        await service.ConnectAsync(TestContext.Current.CancellationToken);
        await service.FreezeAsync(TestContext.Current.CancellationToken);
        await service.UnfreezeAsync(TestContext.Current.CancellationToken);

        activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(item =>
                        item.Action == "connected"
                        && item.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
        activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(item =>
                        item.Action == "frozen" && item.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
        activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(item =>
                        item.Action == "unfrozen"
                        && item.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
    }

    private static ObsWebSocketService CreateService(
        FakeObsServer server,
        string directory,
        string password = "",
        IBusinessActivityLogger? businessActivity = null
    ) =>
        CreateService(
            new ObsConfiguration
            {
                Host = "127.0.0.1",
                Port = server.Port,
                Password = password,
                PauseImageHostDirectory = directory,
            },
            businessActivity
        );

    private static ObsWebSocketService CreateService(
        ObsConfiguration configuration,
        IBusinessActivityLogger? businessActivity = null
    )
    {
        var client = new ObsWebSocketClient(
            Options.Create(configuration),
            NullLogger<ObsWebSocketClient>.Instance
        );
        return new ObsWebSocketService(
            client,
            businessActivity ?? Mock.Of<IBusinessActivityLogger>(),
            NullLogger<ObsWebSocketService>.Instance,
            Options.Create(configuration)
        );
    }

    private static int GetUnusedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
