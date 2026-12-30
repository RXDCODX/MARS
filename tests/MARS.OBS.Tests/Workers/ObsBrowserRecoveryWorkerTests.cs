using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using MARS.OBS.Application.Configuration;
using MARS.OBS.Infrastructure.Services;
using MARS.OBS.Infrastructure.Workers;
using MARS.OBS.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.OBS.Tests.Workers;

public class ObsBrowserRecoveryWorkerTests
{
    [Fact]
    public async Task StuckPageTargetMatchesBrowserSourceAndPressesRefresh()
    {
        const string url = "https://example.com/stuck";
        await using var obs = await FakeObsServer.StartAsync();
        await using var cdp = await FakeCdpServer.StartAsync();
        obs.InputKinds["Browser1"] = "browser_source";
        obs.InputSettings["Browser1"] = new JsonObject { ["url"] = url };
        cdp.AddTarget("page-1", "page", "", url, "about:blank");
        using var temp = new TempDirectory();
        var worker = CreateWorker(obs.Port, cdp, temp.Path, new MutableTimeProvider());

        await worker.RunCycleAsync(TestContext.Current.CancellationToken);

        Assert.Contains("page-1", cdp.EvaluatedTargets);
        Assert.Empty(cdp.NavigatedUrls);
        var press = Assert.Single(
            obs.Requests,
            request => request.RequestType == "PressInputPropertiesButton"
        );
        Assert.Equal("Browser1", press.Data!.Value.GetProperty("inputName").GetString());
        Assert.Equal("refreshnocache", press.Data.Value.GetProperty("propertyName").GetString());
        Assert.Contains(obs.Requests, request => request.RequestType == "GetInputList");
        Assert.Contains(obs.Requests, request => request.RequestType == "GetInputSettings");
    }

    [Fact]
    public async Task StuckPageWithoutMatchingInputIsRecoveredByCdpNavigate()
    {
        const string url = "https://example.com/no-input";
        await using var obs = await FakeObsServer.StartAsync();
        await using var cdp = await FakeCdpServer.StartAsync();
        obs.InputKinds["Other"] = "browser_source";
        obs.InputSettings["Other"] = new JsonObject { ["url"] = "https://example.com/other" };
        cdp.AddTarget("page-1", "page", "  ", url, "about:blank");
        using var temp = new TempDirectory();
        var worker = CreateWorker(obs.Port, cdp, temp.Path, new MutableTimeProvider());

        await worker.RunCycleAsync(TestContext.Current.CancellationToken);

        Assert.Equal([url], cdp.NavigatedUrls);
        Assert.DoesNotContain(
            obs.Requests,
            request => request.RequestType == "PressInputPropertiesButton"
        );
    }

    [Fact]
    public async Task IgnoresIframesTitledPagesNonBlankDocumentsAndNonHttpUrls()
    {
        await using var obs = await FakeObsServer.StartAsync();
        await using var cdp = await FakeCdpServer.StartAsync();
        cdp.AddTarget("iframe-1", "iframe", "", "https://example.com/frame", "about:blank");
        cdp.AddTarget("titled-1", "page", "YouTube", "https://example.com/titled", "about:blank");
        cdp.AddTarget(
            "normal-1",
            "page",
            "",
            "https://example.com/normal",
            "https://example.com/normal"
        );
        cdp.AddTarget("blank-url", "page", "", "about:blank", "about:blank");
        obs.InputKinds["Browser1"] = "browser_source";
        obs.InputSettings["Browser1"] = new JsonObject { ["url"] = "https://example.com/normal" };
        using var temp = new TempDirectory();
        var worker = CreateWorker(obs.Port, cdp, temp.Path, new MutableTimeProvider());

        await worker.RunCycleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["normal-1"], cdp.EvaluatedTargets);
        Assert.Empty(cdp.NavigatedUrls);
        Assert.Empty(obs.Requests);
        Assert.Equal(0, obs.Connections);
    }

    [Fact]
    public async Task CooldownSkipsRepeatedAttemptsAndClearsWhenUrlRecovers()
    {
        const string url = "https://example.com/cooldown";
        await using var obs = await FakeObsServer.StartAsync();
        await using var cdp = await FakeCdpServer.StartAsync();
        obs.InputKinds["Browser1"] = "browser_source";
        obs.InputSettings["Browser1"] = new JsonObject { ["url"] = url };
        var target = cdp.AddTarget("page-1", "page", "", url, "about:blank");
        using var temp = new TempDirectory();
        var time = new MutableTimeProvider();
        var worker = CreateWorker(obs.Port, cdp, temp.Path, time);

        await worker.RunCycleAsync(TestContext.Current.CancellationToken);
        await worker.RunCycleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, PressCount(obs));
        Assert.Single(cdp.EvaluatedTargets);

        time.Advance(TimeSpan.FromSeconds(61));
        await worker.RunCycleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, PressCount(obs));
        Assert.Equal(2, cdp.EvaluatedTargets.Count);

        target.Title = "Loaded";
        await worker.RunCycleAsync(TestContext.Current.CancellationToken);
        target.Title = "";
        await worker.RunCycleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(3, PressCount(obs));
    }

    [Fact]
    public async Task UnavailableCdpIsLoggedAndDoesNotThrow()
    {
        await using var obs = await FakeObsServer.StartAsync();
        using var temp = new TempDirectory();
        var worker = CreateWorker(
            obs.Port,
            new ObsConfiguration { CdpBaseUrl = $"http://127.0.0.1:{GetUnusedPort()}" },
            temp.Path,
            new MutableTimeProvider()
        );

        await worker.RunCycleAsync(TestContext.Current.CancellationToken);

        Assert.Empty(obs.Requests);
    }

    [Fact]
    public async Task UnavailableObsStillFallsBackToCdpNavigate()
    {
        const string url = "https://example.com/obs-down";
        await using var cdp = await FakeCdpServer.StartAsync();
        cdp.AddTarget("page-1", "page", "", url, "about:blank");
        using var temp = new TempDirectory();
        var worker = CreateWorker(
            GetUnusedPort(),
            new ObsConfiguration(),
            temp.Path,
            new MutableTimeProvider(),
            cdpUrl: cdp.BaseUrl
        );

        await worker.RunCycleAsync(TestContext.Current.CancellationToken);

        Assert.Equal([url], cdp.NavigatedUrls);
    }

    [Fact]
    public async Task RunCycleHonorsCancellation()
    {
        await using var obs = await FakeObsServer.StartAsync();
        await using var cdp = await FakeCdpServer.StartAsync();
        using var temp = new TempDirectory();
        var worker = CreateWorker(obs.Port, cdp, temp.Path, new MutableTimeProvider());
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            worker.RunCycleAsync(cts.Token)
        );
    }

    private static int PressCount(FakeObsServer server) =>
        server.Requests.Count(request => request.RequestType == "PressInputPropertiesButton");

    private static ObsBrowserRecoveryWorker CreateWorker(
        int obsPort,
        FakeCdpServer cdp,
        string imageDirectory,
        TimeProvider timeProvider
    ) =>
        CreateWorker(
            obsPort,
            new ObsConfiguration { CdpBaseUrl = cdp.BaseUrl },
            imageDirectory,
            timeProvider,
            cdp.BaseUrl
        );

    private static ObsBrowserRecoveryWorker CreateWorker(
        int obsPort,
        ObsConfiguration configuration,
        string imageDirectory,
        TimeProvider timeProvider,
        string? cdpUrl = null
    )
    {
        configuration.Host = "127.0.0.1";
        configuration.Port = obsPort;
        configuration.PauseImageHostDirectory = imageDirectory;
        configuration.ReloadIntervalSeconds = 1;
        configuration.RetryCooldownSeconds = 60;
        if (cdpUrl is not null)
        {
            configuration.CdpBaseUrl = cdpUrl;
        }

        var client = new ObsWebSocketClient(
            Options.Create(configuration),
            NullLogger<ObsWebSocketClient>.Instance
        );
        return new ObsBrowserRecoveryWorker(
            client,
            new TestHttpClientFactory(),
            Options.Create(configuration),
            NullLogger<ObsBrowserRecoveryWorker>.Instance,
            timeProvider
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
