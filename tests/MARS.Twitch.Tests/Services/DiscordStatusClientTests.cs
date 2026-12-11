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
