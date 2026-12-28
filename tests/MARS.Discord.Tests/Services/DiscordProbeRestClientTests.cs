using System.Net;
using System.Net.Http;
using System.Text;
using MARS.Discord.Application.Configuration;
using MARS.Discord.Application.Models;
using MARS.Discord.Infrastructure.Services.HealthCheck;
using Microsoft.Extensions.Options;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// REST-клиент технической пробы: адреса Discord API v10, заголовок Bot,
/// классификация 401/403/404/5xx/сети/таймаута и отсутствие секретов в ошибках.
/// </summary>
public sealed class DiscordProbeRestClientTests
{
    private const string Token = "super.secret.bot-token-1234567890";
    private const ulong ChannelId = 1234567890123456789;
    private const ulong MessageId = 987654321098765432;

    [Fact]
    public async Task SendPostsContentWithBotTokenAndParsesMessageId()
    {
        HttpRequestMessage? captured = null;
        string? body = null;
        var client = CreateClient(
            async (request, cancellationToken) =>
            {
                captured = request;
                body = await request.Content!.ReadAsStringAsync(cancellationToken);
                return Json(HttpStatusCode.OK, $$"""{"id":"{{MessageId}}"}""");
            }
        );

        var result = await client.SendMessageAsync(
            ChannelId,
            "MARS health check nonce",
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Success);
        Assert.Equal(MessageId, result.MessageId);
        Assert.Equal(DiscordRestErrorKind.None, result.ErrorKind);
        Assert.NotNull(captured);
        Assert.Equal(HttpMethod.Post, captured!.Method);
        Assert.Equal(
            $"https://discord.test/api/v10/channels/{ChannelId}/messages",
            captured.RequestUri!.ToString()
        );
        Assert.Equal("Bot", captured.Headers.Authorization!.Scheme);
        Assert.Equal(Token, captured.Headers.Authorization.Parameter);
        Assert.Contains("MARS health check nonce", body);
    }

    [Fact]
    public async Task DeleteUsesDeleteEndpointAndSucceedsOnNoContent()
    {
        HttpRequestMessage? captured = null;
        var client = CreateClient(
            (request, _) =>
            {
                captured = request;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            }
        );

        var result = await client.DeleteMessageAsync(
            ChannelId,
            MessageId,
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Success);
        Assert.Equal(DiscordRestErrorKind.None, result.ErrorKind);
        Assert.Equal(HttpMethod.Delete, captured!.Method);
        Assert.Equal(
            $"https://discord.test/api/v10/channels/{ChannelId}/messages/{MessageId}",
            captured.RequestUri!.ToString()
        );
    }

    [Fact]
    public async Task UnauthorizedIsClassifiedWithoutLeakingToken()
    {
        var client = CreateClient((_, _) => Send(HttpStatusCode.Unauthorized));

        var result = await client.SendMessageAsync(
            ChannelId,
            "probe",
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Equal(DiscordRestErrorKind.Unauthorized, result.ErrorKind);
        Assert.DoesNotContain(Token, result.Error!, StringComparison.Ordinal);
        Assert.DoesNotContain("discord.test", result.Error!, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task ForbiddenOrNotFoundIsConfigurationError(HttpStatusCode statusCode)
    {
        var client = CreateClient((_, _) => Send(statusCode));

        var result = await client.SendMessageAsync(
            ChannelId,
            "probe",
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Equal(DiscordRestErrorKind.ChannelAccessDenied, result.ErrorKind);
        Assert.Contains(((int)statusCode).ToString(), result.Error!, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task ServerErrorIsClassified(HttpStatusCode statusCode)
    {
        var client = CreateClient((_, _) => Send(statusCode));

        var result = await client.SendMessageAsync(
            ChannelId,
            "probe",
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Equal(DiscordRestErrorKind.ServerError, result.ErrorKind);
        Assert.Contains(((int)statusCode).ToString(), result.Error!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NetworkFailureIsClassifiedAndSanitized()
    {
        var client = CreateClient(
            (_, _) =>
                throw new HttpRequestException(
                    $"connection failed {Token} https://discord.test/?token={Token}"
                )
        );

        var result = await client.SendMessageAsync(
            ChannelId,
            "probe",
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Equal(DiscordRestErrorKind.Network, result.ErrorKind);
        Assert.DoesNotContain(Token, result.Error!, StringComparison.Ordinal);
        Assert.DoesNotContain("discord.test", result.Error!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TimeoutIsClassifiedAsNetwork()
    {
        var client = CreateClient((_, _) => throw new TaskCanceledException("timeout"));

        var result = await client.SendMessageAsync(
            ChannelId,
            "probe",
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Equal(DiscordRestErrorKind.Network, result.ErrorKind);
        Assert.Contains("время ожидания", result.Error!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MalformedSendResponseIsUnknownFailure()
    {
        var client = CreateClient((_, _) => Send(HttpStatusCode.OK, """{"no-id":true}"""));

        var result = await client.SendMessageAsync(
            ChannelId,
            "probe",
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Success);
        Assert.Equal(DiscordRestErrorKind.Unknown, result.ErrorKind);
    }

    [Fact]
    public async Task DeleteFailuresAreClassified()
    {
        var unauthorized = CreateClient((_, _) => Send(HttpStatusCode.Unauthorized));
        var network = CreateClient((_, _) => throw new HttpRequestException("boom"));
        var server = CreateClient((_, _) => Send(HttpStatusCode.NotFound));

        Assert.Equal(
            DiscordRestErrorKind.Unauthorized,
            (
                await unauthorized.DeleteMessageAsync(
                    ChannelId,
                    MessageId,
                    TestContext.Current.CancellationToken
                )
            ).ErrorKind
        );
        Assert.Equal(
            DiscordRestErrorKind.Network,
            (
                await network.DeleteMessageAsync(
                    ChannelId,
                    MessageId,
                    TestContext.Current.CancellationToken
                )
            ).ErrorKind
        );
        Assert.Equal(
            DiscordRestErrorKind.ChannelAccessDenied,
            (
                await server.DeleteMessageAsync(
                    ChannelId,
                    MessageId,
                    TestContext.Current.CancellationToken
                )
            ).ErrorKind
        );
    }

    [Fact]
    public async Task EmptyTokenIsUnauthorizedWithoutRequest()
    {
        var calls = 0;
        var http = new HttpClient(
            new StubHandler(
                (_, _) =>
                {
                    calls++;
                    return Send(HttpStatusCode.OK);
                }
            )
        )
        {
            BaseAddress = new Uri("https://discord.test/api/v10/"),
        };
        var client = new DiscordProbeRestClient(
            http,
            Options.Create(new DiscordConfiguration { Token = "" })
        );

        var send = await client.SendMessageAsync(
            ChannelId,
            "probe",
            TestContext.Current.CancellationToken
        );
        var delete = await client.DeleteMessageAsync(
            ChannelId,
            MessageId,
            TestContext.Current.CancellationToken
        );

        Assert.False(send.Success);
        Assert.Equal(DiscordRestErrorKind.Unauthorized, send.ErrorKind);
        Assert.False(delete.Success);
        Assert.Equal(DiscordRestErrorKind.Unauthorized, delete.ErrorKind);
        Assert.Equal(0, calls);
    }

    private static DiscordProbeRestClient CreateClient(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder
    )
    {
        var http = new HttpClient(new StubHandler(responder))
        {
            BaseAddress = new Uri("https://discord.test/api/v10/"),
        };
        return new DiscordProbeRestClient(
            http,
            Options.Create(new DiscordConfiguration { Token = Token })
        );
    }

    private static Task<HttpResponseMessage> Send(HttpStatusCode statusCode, string? body = null) =>
        Task.FromResult(
            new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(
                    body ?? string.Empty,
                    Encoding.UTF8,
                    "application/json"
                ),
            }
        );

    private static HttpResponseMessage Json(HttpStatusCode statusCode, string body) =>
        new(statusCode) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder
    ) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => responder(request, cancellationToken);
    }
}
