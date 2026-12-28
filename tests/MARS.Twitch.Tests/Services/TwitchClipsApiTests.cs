using System.Net;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.Management;
using MARS.Twitch.Infrastructure.Services.VoiceClips;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Api;
using TwitchLib.Api.Core;
using TwitchLib.Api.Core.Enums;
using TwitchLib.Api.Core.Interfaces;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Tests.Services;

public class TwitchClipsApiTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CreateClipSendsTitleAndReturnsIdAndEditUrl()
    {
        var http = new RecordingHttpMessageHandler(_ => new HttpResponseMessage(
            HttpStatusCode.Accepted
        )
        {
            Content = new StringContent(
                """{"data":[{"id":"clip-1","edit_url":"https://clips.twitch.tv/edit/clip-1"}]}"""
            ),
        });
        var adapter = CreateAdapter(http, "access-token");

        var clip = await adapter.CreateClipAsync("Привет мир", Token);

        Assert.Equal("clip-1", clip.Id);
        Assert.Equal("https://clips.twitch.tv/edit/clip-1", clip.EditUrl);
        var request = Assert.Single(http.Requests);
        Assert.Equal("POST", request.Method);
        Assert.StartsWith(
            "https://api.twitch.tv/helix/clips?",
            request.Url,
            StringComparison.Ordinal
        );
        Assert.Contains(
            $"broadcaster_id={TwitchConstants.ChannelId}",
            request.Url,
            StringComparison.Ordinal
        );
        Assert.Contains(
            $"title={Uri.EscapeDataString("Привет мир")}",
            request.Url,
            StringComparison.Ordinal
        );
        Assert.Equal("client-id", request.ClientId);
        Assert.Equal("Bearer access-token", request.Authorization);
    }

    [Fact]
    public async Task CreateClipErrorDoesNotLeakToken()
    {
        var http = new RecordingHttpMessageHandler(_ => new HttpResponseMessage(
            HttpStatusCode.Unauthorized
        )
        {
            Content = new StringContent(
                """{"error":"Unauthorized","status":401,"message":"Invalid token"}"""
            ),
        });
        var adapter = CreateAdapter(http, "super-secret-token");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            adapter.CreateClipAsync("фраза", Token)
        );

        Assert.Contains("401", exception.Message);
        Assert.DoesNotContain("super-secret-token", exception.Message);
    }

    [Fact]
    public async Task GetClipUrlQueriesTwitchByIdWithOwnerToken()
    {
        var handler = new StubClipsHttpHandler(
            """{"data":[{"id":"clip-42","url":"https://clips.twitch.tv/ReadyClip"}],"pagination":{}}"""
        );
        var adapter = CreateAdapter(handler, "access-token");

        var url = await adapter.GetClipUrlAsync("clip-42", Token);

        Assert.Equal("https://clips.twitch.tv/ReadyClip", url);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("GET", request.Method);
        Assert.Contains("/clips?", request.Url, StringComparison.Ordinal);
        Assert.Contains("id=clip-42", request.Url, StringComparison.Ordinal);
        Assert.Equal("client-id", request.ClientId);
        Assert.Equal("access-token", request.AccessToken);
    }

    [Fact]
    public async Task GetClipUrlReturnsNullWhileClipIsNotAvailable()
    {
        var handler = new StubClipsHttpHandler("""{"data":[],"pagination":{}}""");
        var adapter = CreateAdapter(handler, "access-token");

        Assert.Null(await adapter.GetClipUrlAsync("clip-42", Token));
    }

    private static TwitchClipsApi CreateAdapter(
        RecordingHttpMessageHandler http,
        string accessToken
    )
    {
        var api = new TwitchAPI(
            null,
            new NoOpRateLimiter(),
            new ApiSettings { ClientId = "client-id" },
            new StubClipsHttpHandler("""{"data":[]}""")
        );
        return new TwitchClipsApi(
            api,
            CreateTokenService(accessToken),
            new StubHttpClientFactory(http),
            NullLogger<TwitchClipsApi>.Instance
        );
    }

    private static TwitchClipsApi CreateAdapter(StubClipsHttpHandler handler, string accessToken)
    {
        var api = new TwitchAPI(
            null,
            new NoOpRateLimiter(),
            new ApiSettings { ClientId = "client-id" },
            handler
        );
        return new TwitchClipsApi(
            api,
            CreateTokenService(accessToken),
            new StubHttpClientFactory(
                new RecordingHttpMessageHandler(_ => new HttpResponseMessage())
            ),
            NullLogger<TwitchClipsApi>.Instance
        );
    }

    private static TokenService CreateTokenService(string accessToken)
    {
        var api = new Mock<ITwitchAPI>();
        api.SetupGet(instance => instance.Settings)
            .Returns(new ApiSettings { ClientId = "client-id" });
        var service = new TokenService(
            api.Object,
            NullLogger<TokenService>.Instance,
            Mock.Of<IDbContextFactory<TwitchDbContext>>(),
            new ConfigurationBuilder().Build(),
            Mock.Of<ITwitchAuthNotifier>(),
            Mock.Of<IBusinessActivityLogger>(),
            TimeProvider.System
        )
        {
            Token = new TokenInfo
            {
                AccessToken = accessToken,
                RefreshToken = "refresh-token",
                ExpiresIn = TimeSpan.FromHours(1),
                WhenCreated = DateTime.UtcNow,
            },
        };
        return service;
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class RecordingHttpMessageHandler(
        Func<HttpRequestMessage, HttpResponseMessage> respond
    ) : HttpMessageHandler
    {
        public List<(
            string Method,
            string Url,
            string? ClientId,
            string? Authorization
        )> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Requests.Add(
                (
                    request.Method.Method,
                    request.RequestUri!.AbsoluteUri,
                    request.Headers.TryGetValues("Client-Id", out var clientIds)
                        ? clientIds.Single()
                        : null,
                    request.Headers.Authorization?.ToString()
                )
            );
            return Task.FromResult(respond(request));
        }
    }

    private sealed class StubClipsHttpHandler(string body) : IHttpCallHandler
    {
        public List<(
            string Url,
            string Method,
            string? ClientId,
            string? AccessToken
        )> Requests { get; } = [];

        public Task<KeyValuePair<int, string>> GeneralRequestAsync(
            string url,
            string method,
            string payload = null!,
            ApiVersion api = ApiVersion.Helix,
            string clientId = null!,
            string accessToken = null!
        )
        {
            Requests.Add((url, method, clientId, accessToken));
            return Task.FromResult(new KeyValuePair<int, string>(200, body));
        }

        public Task PutBytesAsync(string url, byte[] payload) => Task.CompletedTask;

        public Task<int> RequestReturnResponseCodeAsync(
            string url,
            string method,
            List<KeyValuePair<string, string>> getParams = null!
        ) => Task.FromResult(200);
    }
}
