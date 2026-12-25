using System.Net;
using System.Net.Http.Headers;
using MARS.Discord.Infrastructure.Services.Gateway;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// REST-проверка токена gateway — точный GET /users/@me с bot-авторизацией,
/// 401 выделяется как Unauthorized, остальные статусы не путаются с ним.
/// </summary>
public class DSharpPlusGatewayClientTests
{
    [Fact]
    public async Task TokenProbeCallsUsersMeWithBotAuthorization()
    {
        HttpRequestMessage? captured = null;
        HttpRequestHeaders? capturedHeaders = null;
        using var httpClient = new HttpClient(
            new DelegateHandler(request =>
            {
                captured = request;
                capturedHeaders = request.Headers;
                return new HttpResponseMessage(HttpStatusCode.OK);
            })
        );

        await DSharpPlusGatewayClient.VerifyTokenWithHttpAsync(
            httpClient,
            "test-bot-token",
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(captured);
        Assert.Equal(HttpMethod.Get, captured!.Method);
        Assert.Equal("https://discord.com/api/v10/users/@me", captured.RequestUri!.ToString());
        Assert.Equal(
            new AuthenticationHeaderValue("Bot", "test-bot-token"),
            capturedHeaders!.Authorization
        );
    }

    [Fact]
    public async Task UnauthorizedResponseHasUnauthorizedStatus()
    {
        using var httpClient = new HttpClient(
            new DelegateHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized))
        );

        var exception = await Assert.ThrowsAsync<HttpRequestException>(async () =>
            await DSharpPlusGatewayClient.VerifyTokenWithHttpAsync(
                httpClient,
                "test-bot-token",
                TestContext.Current.CancellationToken
            )
        );

        Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
        Assert.DoesNotContain("test-bot-token", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ServerErrorIsNotUnauthorized()
    {
        using var httpClient = new HttpClient(
            new DelegateHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError))
        );

        var exception = await Assert.ThrowsAsync<HttpRequestException>(async () =>
            await DSharpPlusGatewayClient.VerifyTokenWithHttpAsync(
                httpClient,
                "test-bot-token",
                TestContext.Current.CancellationToken
            )
        );

        Assert.Equal(HttpStatusCode.InternalServerError, exception.StatusCode);
    }

    private sealed class DelegateHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(respond(request));
    }
}
