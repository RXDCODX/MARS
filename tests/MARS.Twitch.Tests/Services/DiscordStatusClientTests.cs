using System.Net;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Twitch.Infrastructure.Services.ServerStats;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Клиент статуса Discord: сеть подменена обработчиком, проверяется разбор
/// конверта и мягкий отказ, чтобы панель показывала offline вместо 500.
/// </summary>
public sealed class DiscordStatusClientTests
{
    private static readonly Uri BaseAddress = new("http://discord:8080/");

    [Fact]
    public async Task SuccessfulEnvelopeIsParsed()
    {
        var client = CreateClient(_ =>
            Json(
                """
                {
                  "success": true,
                  "data": {
                    "isConnected": true,
                    "ttsRelay": {
                      "isVoiceRoutingEnabled": true,
                      "gatewayConnected": true,
                      "lavalinkConnected": true,
                      "ttsHubConnected": true,
                      "targetUserInChannel": true,
                      "botInChannel": true,
                      "lastError": null
                    }
                  }
                }
                """
            )
        );

        var status = await client.GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(status);
        Assert.True(status.IsConnected);
        Assert.NotNull(status.TtsRelay);
        Assert.True(status.TtsRelay.IsVoiceRoutingEnabled);
    }

    [Fact]
    public async Task GatewayDiagnosticsAreParsed()
    {
        var client = CreateClient(_ =>
            Json(
                """
                {
                  "success": true,
                  "data": {
                    "isConnected": false,
                    "state": "Reconnecting",
                    "lastConnectedAtUtc": "2026-12-25T10:00:00Z",
                    "lastDisconnectedAtUtc": "2026-12-25T10:01:00Z",
                    "disconnectReason": "heartbeat-timeout",
                    "lastError": "heartbeat не приходил",
                    "lastHeartbeatAtUtc": "2026-12-25T10:00:55Z",
                    "lastHeartbeatLatencyMs": 37,
                    "reconnectAttempts": 3,
                    "nextReconnectAtUtc": "2026-12-25T10:01:04Z",
                    "ttsRelay": null
                  }
                }
                """
            )
        );

        var status = await client.GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(status);
        Assert.False(status.IsConnected);
        Assert.Equal("Reconnecting", status.State);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.Zero),
            status.LastConnectedAtUtc
        );
        Assert.Equal(
            new DateTimeOffset(2026, 12, 25, 10, 1, 0, TimeSpan.Zero),
            status.LastDisconnectedAtUtc
        );
        Assert.Equal("heartbeat-timeout", status.DisconnectReason);
        Assert.Equal("heartbeat не приходил", status.LastError);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 25, 10, 0, 55, TimeSpan.Zero),
            status.LastHeartbeatAtUtc
        );
        Assert.Equal(37, status.LastHeartbeatLatencyMs);
        Assert.Equal(3, status.ReconnectAttempts);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 25, 10, 1, 4, TimeSpan.Zero),
            status.NextReconnectAtUtc
        );
    }

    [Fact]
    public async Task HealthCheckFieldsAreParsed()
    {
        var client = CreateClient(_ =>
            Json(
                """
                {
                  "success": true,
                  "data": {
                    "isConnected": true,
                    "ttsRelay": null,
                    "healthCheckConfigured": true,
                    "healthCheckChannelId": "1234567890123456789",
                    "healthCheckState": "Failed",
                    "healthCheckLastRunAtUtc": "2026-12-28T10:00:00Z",
                    "healthCheckLastSuccessAtUtc": "2026-12-28T09:55:00Z",
                    "healthCheckLastLatencyMs": 55,
                    "healthCheckNextRunAtUtc": "2026-12-28T10:10:00Z",
                    "healthCheckConsecutiveFailures": 2,
                    "healthCheckLastError": "probe-timeout"
                  }
                }
                """
            )
        );

        var status = await client.GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(status);
        Assert.True(status.HealthCheckConfigured);
        Assert.Equal("1234567890123456789", status.HealthCheckChannelId);
        Assert.Equal("Failed", status.HealthCheckState);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero),
            status.HealthCheckLastRunAtUtc
        );
        Assert.Equal(
            new DateTimeOffset(2026, 12, 28, 9, 55, 0, TimeSpan.Zero),
            status.HealthCheckLastSuccessAtUtc
        );
        Assert.Equal(55, status.HealthCheckLastLatencyMs);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 28, 10, 10, 0, TimeSpan.Zero),
            status.HealthCheckNextRunAtUtc
        );
        Assert.Equal(2, status.HealthCheckConsecutiveFailures);
        Assert.Equal("probe-timeout", status.HealthCheckLastError);
    }

    [Fact]
    public async Task UnsuccessfulEnvelopeYieldsNull()
    {
        var client = CreateClient(_ =>
            Json("""{"success":false,"message":"Discord недоступен","data":null}""")
        );

        Assert.Null(await client.GetStatusAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task TransportFailureIsSoftAndYieldsNull()
    {
        var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.BadGateway));

        Assert.Null(await client.GetStatusAsync(TestContext.Current.CancellationToken));
    }

    private static DiscordStatusClient CreateClient(
        Func<HttpRequestMessage, HttpResponseMessage> responder
    ) =>
        new(
            new StubHttpClientFactory(responder),
            Options.Create(new ServiceEndpoints { Discord = "http://discord:8080" }),
            NullLogger<DiscordStatusClient>.Instance
        );

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body) };

    private sealed class StubHttpClientFactory(
        Func<HttpRequestMessage, HttpResponseMessage> responder
    ) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(new StubHandler(responder), disposeHandler: false) { BaseAddress = BaseAddress };

        private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
            : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken
            ) => Task.FromResult(responder(request));
        }
    }
}
