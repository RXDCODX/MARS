using System.Net;
using System.Text.Json;
using MARS.AudioController.Models;
using MARS.Platform.Infrastructure.Http;

namespace MARS.AudioController.Integration.Tests;

public sealed class AudioControllerContractTests
{
    [Fact]
    public async Task RealClientUsesMixerRoutesAndParsesOperationResult()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AudioControllerHostFixture.StartAsync(cancellationToken);
        var client = host.CreateClient();

        var mute = await client.MuteAsync(["obs64"], cancellationToken);

        Assert.Equal(2, mute.MutedSessionCount);
        Assert.Equal(["chrome", "spotify"], mute.MutedProcessNames);
        Assert.Equal(["obs64"], host.Mixer.LastExcludedProcessNames);

        var unmute = await client.UnmuteAsync(cancellationToken);
        Assert.Equal(2, unmute.UnmutedSessionCount);

        var sessions = await client.GetMutedSessionsAsync(cancellationToken);
        Assert.Equal(2, sessions.Sessions.Count);
        Assert.Equal("chrome", sessions.Sessions[0].ProcessName);
        Assert.Equal(1234u, sessions.Sessions[0].ProcessId);
    }

    [Fact]
    public async Task RealClientUsesMicrophoneRoutesAndMapsState()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AudioControllerHostFixture.StartAsync(cancellationToken);
        var client = host.CreateClient();

        var initial = await client.GetMicrophoneVolumeAsync(cancellationToken);

        Assert.Equal(0.4f, initial.Volume);
        Assert.Equal("40%", initial.VolumePercent);
        Assert.Equal("Test Microphone", initial.DeviceName);
        Assert.False(initial.IsMuted);

        var set = await client.SetMicrophoneVolumeAsync(0.5f, cancellationToken);
        Assert.Equal(0.4f, set.PreviousVolume);
        Assert.Equal(0.5f, set.CurrentVolume);
        Assert.Equal(0.5f, host.Device.Volume);

        var max = await client.SetMicrophoneVolumeToMaxAsync(cancellationToken);
        Assert.Equal(0.5f, max.PreviousVolume);
        Assert.Equal(1f, max.CurrentVolume);
        Assert.Equal("100%", max.CurrentVolumePercent);
        Assert.Equal(1f, host.Device.Volume);
    }

    [Fact]
    public async Task FailedOperationResultBecomesUnavailableException()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AudioControllerHostFixture.StartAsync(cancellationToken);
        var client = host.CreateClient();

        await Assert.ThrowsAsync<AudioControllerUnavailableException>(() =>
            client.SetMicrophoneVolumeAsync(2f, cancellationToken)
        );

        host.Mixer.ThrowOnMute = true;
        var exception = await Assert.ThrowsAsync<AudioControllerUnavailableException>(() =>
            client.MuteAsync(cancellationToken: cancellationToken)
        );
        Assert.Contains("Audio session manager unavailable", exception.Message);
    }

    [Fact]
    public async Task ProtectedRoutesRequireApiKeyButHealthAndRootStayOpen()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AudioControllerHostFixture.StartAsync(cancellationToken);
        using var http = new HttpClient { BaseAddress = new Uri(host.BaseUrl) };

        using var unauthorized = await http.GetAsync("api/Microphone/volume", cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        using var wrongKeyRequest = new HttpRequestMessage(HttpMethod.Get, "api/Microphone/volume");
        wrongKeyRequest.Headers.Add("X-Api-Key", "wrong-key");
        using var wrongKey = await http.SendAsync(wrongKeyRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongKey.StatusCode);

        using var authorizedRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "api/Microphone/volume"
        );
        authorizedRequest.Headers.Add("X-Api-Key", AudioControllerHostFixture.ApiKey);
        using var authorized = await http.SendAsync(authorizedRequest, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, authorized.StatusCode);
        using var document = JsonDocument.Parse(
            await authorized.Content.ReadAsStringAsync(cancellationToken)
        );
        Assert.True(document.RootElement.GetProperty("success").GetBoolean());

        using var health = await http.GetAsync("health/live", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        using var root = await http.GetAsync("/", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, root.StatusCode);
        Assert.Contains(
            "MARS.AudioController",
            await root.Content.ReadAsStringAsync(cancellationToken)
        );
    }

    [Fact]
    public async Task RealClientHealthCheckReflectsHostAvailability()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AudioControllerHostFixture.StartAsync(cancellationToken);
        var client = host.CreateClient();

        Assert.Equal(host.BaseUrl, client.ServiceEndpoint);
        Assert.True(await client.CheckHealthAsync(cancellationToken));
    }
}
