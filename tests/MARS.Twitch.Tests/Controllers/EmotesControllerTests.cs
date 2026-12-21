using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel;
using MARS.Twitch.Api.Controllers;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Services.Emotes;
using MARS.Twitch.Tests.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Twitch.Tests.Controllers;

public class EmotesControllerTests
{
    private readonly TwitchTestDbContextFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CatalogUsesCacheAndBuildsSameOriginImageUrl()
    {
        var cache = new InMemoryEmoteCatalogCache();
        await cache.SetCatalogAsync(
            [
                new EmoteCatalogEntry
                {
                    Provider = EmoteProviderConstants.SevenTv,
                    Scope = EmoteProviderConstants.ChannelScope,
                    EmoteId = "emote-1",
                    Name = "pepeLaugh",
                    Flags = 1,
                    Animated = true,
                    ZeroWidth = true,
                    Width = 112,
                    Height = 112,
                    ContentType = "image/webp",
                },
            ],
            Token
        );
        var controller = CreateController(cache);

        var response = await controller.GetCatalog(Token);

        var payload = Assert.IsType<OperationResult<List<EmoteDto>>>(
            Assert.IsType<OkObjectResult>(response.Result).Value
        );
        Assert.True(payload.Success);
        var dto = Assert.Single(payload.Result!);
        Assert.Equal("pepeLaugh", dto.Name);
        Assert.Equal("/api/Twitch/emotes/7tv/channel/emote-1/image", dto.ImageUrl);
    }

    [Fact]
    public async Task CatalogFallsBackToDatabaseAndCachesResult()
    {
        await using (var db = await _factory.CreateDbContextAsync(Token))
        {
            db.Emotes.RemoveRange(db.Emotes);
            db.Emotes.Add(
                new ChatEmote
                {
                    Provider = EmoteProviderConstants.Bttv,
                    Scope = EmoteProviderConstants.GlobalScope,
                    EmoteId = "b1",
                    Name = "LULW",
                    ContentType = "image/webp",
                    ImageBytes = [1, 2, 3],
                }
            );
            await db.SaveChangesAsync(Token);
        }

        var cache = new InMemoryEmoteCatalogCache();
        var controller = CreateController(cache);

        var response = await controller.GetCatalog(Token);

        var payload = Assert.IsType<OperationResult<List<EmoteDto>>>(
            Assert.IsType<OkObjectResult>(response.Result).Value
        );
        Assert.Equal("LULW", Assert.Single(payload.Result!).Name);
        Assert.NotNull(cache.Catalog);
        Assert.Single(cache.Catalog);
    }

    [Fact]
    public async Task ImageIsReadFromDatabaseThenServedFromCacheWithHeaders()
    {
        await using (var db = await _factory.CreateDbContextAsync(Token))
        {
            db.Emotes.RemoveRange(db.Emotes);
            db.Emotes.Add(
                new ChatEmote
                {
                    Provider = EmoteProviderConstants.SevenTv,
                    Scope = EmoteProviderConstants.ChannelScope,
                    EmoteId = "emote-1",
                    Name = "pepeLaugh",
                    ContentType = "image/webp",
                    ImageBytes = [7, 8, 9],
                }
            );
            await db.SaveChangesAsync(Token);
        }

        var cache = new InMemoryEmoteCatalogCache();
        var controller = CreateController(cache);

        var result = await controller.GetImage("7TV", "CHANNEL", "emote-1", Token);

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal([7, 8, 9], file.FileContents);
        Assert.Equal("image/webp", file.ContentType);
        Assert.Equal(
            "public, max-age=604800, immutable",
            controller.Response.Headers["Cache-Control"].ToString()
        );
        Assert.False(string.IsNullOrWhiteSpace(controller.Response.Headers["ETag"].ToString()));
        Assert.True(
            cache.Images.ContainsKey(InMemoryEmoteCatalogCache.Key("7tv", "channel", "emote-1"))
        );

        await using (var db = await _factory.CreateDbContextAsync(Token))
        {
            db.Emotes.RemoveRange(db.Emotes);
            await db.SaveChangesAsync(Token);
        }

        var second = await controller.GetImage("7tv", "channel", "emote-1", Token);
        Assert.Equal([7, 8, 9], Assert.IsType<FileContentResult>(second).FileContents);
    }

    [Fact]
    public async Task MissingImageReturnsNotFound()
    {
        await using (var db = await _factory.CreateDbContextAsync(Token))
        {
            db.Emotes.RemoveRange(db.Emotes);
            await db.SaveChangesAsync(Token);
        }

        var controller = CreateController(new InMemoryEmoteCatalogCache());

        var result = await controller.GetImage("7tv", "channel", "missing", Token);

        Assert.IsType<NotFoundResult>(result);
    }

    private EmotesController CreateController(IEmoteCatalogCache cache)
    {
        var controller = new EmotesController(
            cache,
            _factory,
            NullLogger<EmotesController>.Instance
        );
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext(),
        };
        return controller;
    }
}
