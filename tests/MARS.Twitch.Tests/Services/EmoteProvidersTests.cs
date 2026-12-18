using System.Net;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.Emotes;
using MARS.Twitch.Infrastructure.Services.Management;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TwitchLib.Api.Interfaces;

namespace MARS.Twitch.Tests.Services;

public class EmoteProvidersTests
{
    private readonly TwitchTestDbContextFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SevenTvProviderParsesGlobalAndChannelSetsWithMaxWebp()
    {
        var handler = new StubHttpMessageHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/emote-sets/global", StringComparison.Ordinal))
            {
                return StubHttpMessageHandler.Json(
                    """{"emotes":[{"id":"g1","name":"GlobalSmile","data":{"name":"GlobalSmile","flags":0,"animated":false,"host":{"url":"//cdn.7tv.app/emote/g1","files":[{"name":"1x.webp","width":28,"height":28},{"name":"4x.webp","width":112,"height":112}]}}}]}"""
                );
            }

            if (path.Contains("/users/", StringComparison.Ordinal))
            {
                return StubHttpMessageHandler.Json("""{"emote_sets":[{"id":"set-1"}]}""");
            }

            return StubHttpMessageHandler.Json(
                """{"emotes":[{"id":"c1","name":"pepeLaugh","data":{"name":"pepeLaugh","flags":1,"animated":true,"host":{"url":"//cdn.7tv.app/emote/c1","files":[{"name":"2x.webp","width":56,"height":56},{"name":"4x.webp","width":112,"height":112}]}}}]}"""
            );
        });

        var provider = new SevenTvEmoteProvider(
            new StubHttpClientFactory(handler),
            NullLogger<SevenTvEmoteProvider>.Instance
        );

        var emotes = await provider.FetchAsync(Token);

        Assert.Equal(2, emotes.Count);
        var global = Assert.Single(emotes, e => e.Scope == "global");
        Assert.Equal("GlobalSmile", global.Name);
        Assert.Equal("https://cdn.7tv.app/emote/g1/4x.webp", global.ImageUrls[0]);
        var channel = Assert.Single(emotes, e => e.Scope == "channel");
        Assert.Equal("pepeLaugh", channel.Name);
        Assert.Equal(112, channel.Width);
        Assert.True(channel.Animated);
        Assert.True(channel.ZeroWidth);
        Assert.Equal("https://cdn.7tv.app/emote/c1/4x.webp", channel.ImageUrls[0]);
    }

    [Fact]
    public async Task BttvProviderParsesGlobalAndChannelAndPreservesCode()
    {
        var handler = new StubHttpMessageHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            return path.EndsWith("/emotes/global", StringComparison.Ordinal)
                ? StubHttpMessageHandler.Json(
                    """[{"id":"b1","code":"LULW","imageType":"webp","animated":true,"modifier":false}]"""
                )
                : StubHttpMessageHandler.Json(
                    """{"channelEmotes":[],"sharedEmotes":[{"id":"b2","code":":tf:","imageType":"gif","animated":true,"modifier":true}]}"""
                );
        });

        var provider = new BttvEmoteProvider(
            new StubHttpClientFactory(handler),
            NullLogger<BttvEmoteProvider>.Instance
        );

        var emotes = await provider.FetchAsync(Token);

        Assert.Equal(2, emotes.Count);
        var global = Assert.Single(emotes, e => e.Scope == "global");
        Assert.Equal("LULW", global.Name);
        Assert.True(global.Animated);
        Assert.Equal("https://cdn.betterttv.net/emote/b1/3x.webp", global.ImageUrls[0]);
        var channel = Assert.Single(emotes, e => e.Scope == "channel");
        Assert.Equal(":tf:", channel.Name);
        Assert.True(channel.ZeroWidth);
        Assert.Contains("https://cdn.betterttv.net/emote/b2/3x.gif", channel.ImageUrls);
    }

    [Fact]
    public async Task FfzProviderPrefersAnimatedAndHighestScaleAndAllowsMissingRoom()
    {
        var handler = new StubHttpMessageHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/room/id/785975641", StringComparison.Ordinal))
            {
                return StubHttpMessageHandler.Json("{}", HttpStatusCode.NotFound);
            }

            return StubHttpMessageHandler.Json(
                """{"set":{"id":3,"emoticons":[{"id":10,"name":"cat","width":28,"height":28,"urls":{"1":"https://cdn.frankerfacez.com/emote/10/1","2":"https://cdn.frankerfacez.com/emote/10/2","4":"https://cdn.frankerfacez.com/emote/10/4","animated":{"4":"https://cdn.frankerfacez.com/emote/10/animated/4.webp"}}}]}}"""
            );
        });

        var provider = new FfzEmoteProvider(
            new StubHttpClientFactory(handler),
            NullLogger<FfzEmoteProvider>.Instance
        );

        var emote = Assert.Single(await provider.FetchAsync(Token));

        Assert.Equal("cat", emote.Name);
        Assert.Equal("global", emote.Scope);
        Assert.True(emote.Animated);
        Assert.Equal(28, emote.Width);
        Assert.Equal("https://cdn.frankerfacez.com/emote/10/animated/4.webp", emote.ImageUrls[0]);
        Assert.Contains("https://cdn.frankerfacez.com/emote/10/4", emote.ImageUrls);
    }

    [Fact]
    public async Task TwitchProviderFailsGracefullyWithoutToken()
    {
        var api = Mock.Of<ITwitchAPI>();
        var tokenService = new TokenService(
            api,
            NullLogger<TokenService>.Instance,
            _factory,
            new ConfigurationBuilder().Build(),
            Mock.Of<ITwitchAuthNotifier>(),
            Mock.Of<IBusinessActivityLogger>(),
            TimeProvider.System
        );
        var provider = new TwitchEmoteProvider(
            api,
            tokenService,
            NullLogger<TwitchEmoteProvider>.Instance
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() => provider.FetchAsync(Token));
    }

    [Fact]
    public async Task ImageDownloaderSkipsNonImageAndFallsBackToNextUrl()
    {
        var requested = new List<string>();
        var handler = new StubHttpMessageHandler(request =>
        {
            requested.Add(request.RequestUri!.ToString());
            return request.RequestUri!.ToString().Contains("bad", StringComparison.Ordinal)
                ? StubHttpMessageHandler.Image([1, 2], "text/html")
                : StubHttpMessageHandler.Image([4, 5, 6], "image/webp");
        });
        var downloader = new EmoteImageDownloader(
            new StubHttpClientFactory(handler),
            NullLogger<EmoteImageDownloader>.Instance
        );

        var result = await downloader.DownloadAsync(
            ["https://cdn.example/bad.webp", "https://cdn.example/good.webp"],
            Token
        );

        Assert.NotNull(result);
        Assert.Equal([4, 5, 6], result.Bytes);
        Assert.Equal("image/webp", result.ContentType);
        Assert.Equal(2, requested.Count);
        Assert.Null(await downloader.DownloadAsync(["ftp://example.com/a.png"], Token));
    }
}
