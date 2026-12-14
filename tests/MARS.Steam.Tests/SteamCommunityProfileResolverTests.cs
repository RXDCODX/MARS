using System.Net;
using System.Text;
using MARS.Steam.Infrastructure.External;
using MARS.Steam.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Steam.Tests;

/// <summary>
/// Разрешение ссылок на профиль Steam без Web API key.
/// </summary>
public sealed class SteamCommunityProfileResolverTests
{
    [Fact]
    public async Task NumericProfileLinkNeedsNoNetwork()
    {
        var handler = new StubHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound))
        );
        var resolver = Create(handler);

        var steamId = await resolver.ResolveAsync(
            "https://steamcommunity.com/profiles/76561197960287930",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("76561197960287930", steamId);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task VanityIsResolvedThroughProfileXml()
    {
        var handler = new StubHttpMessageHandler(
            (_, _) =>
                Task.FromResult(
                    new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(
                            "<profile><steamID64>76561197960287930</steamID64></profile>",
                            Encoding.UTF8,
                            "text/xml"
                        ),
                    }
                )
        );
        var resolver = Create(handler);

        var steamId = await resolver.ResolveAsync(
            "https://steamcommunity.com/id/RXDCODX",
            TestContext.Current.CancellationToken
        );

        Assert.Equal("76561197960287930", steamId);
        Assert.Contains("id/RXDCODX/?xml=1", handler.Requests[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingVanityReturnsNull()
    {
        var handler = new StubHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound))
        );
        var resolver = Create(handler);

        Assert.Null(
            await resolver.ResolveAsync(
                "https://steamcommunity.com/id/unknown",
                TestContext.Current.CancellationToken
            )
        );
    }

    [Fact]
    public async Task VanityWithoutSteamIdTagReturnsNull()
    {
        var handler = new StubHttpMessageHandler(
            (_, _) =>
                Task.FromResult(
                    new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("<profile></profile>"),
                    }
                )
        );
        var resolver = Create(handler);

        Assert.Null(await resolver.ResolveAsync("RXDCODX", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task NetworkFailureIsHandled()
    {
        var handler = new StubHttpMessageHandler(
            (_, _) => throw new HttpRequestException("нет сети")
        );
        var resolver = Create(handler);

        Assert.Null(
            await resolver.ResolveAsync(
                "https://steamcommunity.com/id/RXDCODX",
                TestContext.Current.CancellationToken
            )
        );
    }

    [Fact]
    public async Task InvalidInputReturnsNullWithoutRequest()
    {
        var handler = new StubHttpMessageHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK))
        );
        var resolver = Create(handler);

        Assert.Null(
            await resolver.ResolveAsync("not-a-profile", TestContext.Current.CancellationToken)
        );
        Assert.Empty(handler.Requests);
    }

    private static SteamCommunityProfileResolver Create(HttpMessageHandler handler) =>
        new(new StubHttpClientFactory(handler), NullLogger<SteamCommunityProfileResolver>.Instance);
}
