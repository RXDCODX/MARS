using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.Emotes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Twitch.Tests.Services;

/// <summary>
/// Каталог эмодзи: гидратация из PostgreSQL, синхронизация провайдеров и
/// наполнение Redis-кэша без обращения к сети в тестах.
/// </summary>
public class EmoteCatalogServiceTests
{
    private readonly TwitchTestDbContextFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task HydrateLoadsLegacySevenTvNamesWithoutNetwork()
    {
        await SeedLegacyAsync("PogChamp", "monkaW");
        var cache = new InMemoryEmoteCatalogCache();
        var service = CreateService(cache, []);

        await service.HydrateFromDatabaseAsync(Token);

        Assert.True(service.IsEmote("PogChamp"));
        Assert.True(service.IsEmote("pogchamp"));
        Assert.False(service.IsEmote("привет"));
        Assert.Contains("PogChamp", cache.SevenTvNames);
    }

    [Fact]
    public async Task HydrateLoadsEmotesAndImagesIntoCache()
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
                    Flags = 1,
                    Animated = true,
                    ZeroWidth = true,
                    Width = 112,
                    Height = 112,
                    ContentType = "image/webp",
                    ImageBytes = [4, 5, 6],
                    UpdatedAt = DateTime.UtcNow,
                }
            );
            await db.SaveChangesAsync(Token);
        }

        var cache = new InMemoryEmoteCatalogCache();
        var service = CreateService(cache, []);

        await service.HydrateFromDatabaseAsync(Token);

        Assert.True(service.IsEmote("pepelaugh"));
        Assert.NotNull(cache.Catalog);
        Assert.Single(cache.Catalog);
        Assert.Equal("pepeLaugh", cache.Catalog[0].Name);
        var cachedImage = cache.Images[InMemoryEmoteCatalogCache.Key("7tv", "channel", "emote-1")];
        Assert.Equal([4, 5, 6], cachedImage.Bytes);
        Assert.Equal("image/webp", cachedImage.ContentType);
    }

    [Fact]
    public async Task SyncStoresEmoteAndSkipsUnchangedImageDownload()
    {
        var cache = new InMemoryEmoteCatalogCache();
        var provider = new FakeEmoteProvider(
            EmoteProviderConstants.SevenTv,
            () =>
                [
                    new ProviderEmote(
                        EmoteProviderConstants.SevenTv,
                        EmoteProviderConstants.ChannelScope,
                        "e1",
                        "pepeLaugh",
                        1,
                        true,
                        true,
                        112,
                        112,
                        ["https://cdn.7tv.app/emote/e1/4x.webp"]
                    ),
                ]
        );
        var downloader = new FakeEmoteImageDownloader
        {
            Handler = _ => new DownloadedEmoteImage([9, 8, 7], "image/webp"),
        };
        var service = CreateService(cache, [provider], downloader);

        Assert.True(await service.SyncProviderAsync(provider, Token));
        await using (var db = await _factory.CreateDbContextAsync(Token))
        {
            var row = await db.Emotes.SingleAsync(Token);
            Assert.Equal("pepeLaugh", row.Name);
            Assert.Equal([9, 8, 7], row.ImageBytes);
            Assert.True(row.ZeroWidth);
            Assert.True(row.Animated);
            Assert.Equal("pepeLaugh", (await db.SevenTvEmotes.SingleAsync(Token)).Name);
            var state = await db.EmoteProviderStates.SingleAsync(Token);
            Assert.NotNull(state.LastSyncedAt);
        }

        Assert.Equal(1, downloader.Calls);
        Assert.Contains("pepeLaugh", cache.SevenTvNames);
        var downloaded = cache.Images[InMemoryEmoteCatalogCache.Key("7tv", "channel", "e1")];
        Assert.Equal([9, 8, 7], downloaded.Bytes);
        Assert.Equal("image/webp", downloaded.ContentType);

        Assert.True(await service.SyncProviderAsync(provider, Token));
        Assert.Equal(1, downloader.Calls);
    }

    [Fact]
    public async Task SyncRemovesEmotesMissingFromProvider()
    {
        var cache = new InMemoryEmoteCatalogCache();
        var current = new List<ProviderEmote>
        {
            new(
                EmoteProviderConstants.Bttv,
                EmoteProviderConstants.GlobalScope,
                "e1",
                "first",
                0,
                false,
                false,
                null,
                null,
                ["https://cdn.betterttv.net/emote/e1/3x.webp"]
            ),
            new(
                EmoteProviderConstants.Bttv,
                EmoteProviderConstants.GlobalScope,
                "e2",
                "second",
                0,
                false,
                false,
                null,
                null,
                ["https://cdn.betterttv.net/emote/e2/3x.webp"]
            ),
        };
        var provider = new FakeEmoteProvider(EmoteProviderConstants.Bttv, () => current);
        var service = CreateService(cache, [provider]);

        Assert.True(await service.SyncProviderAsync(provider, Token));
        current = [current[1]];
        Assert.True(await service.SyncProviderAsync(provider, Token));

        await using var db = await _factory.CreateDbContextAsync(Token);
        var names = await db.Emotes.Select(e => e.Name).ToListAsync(Token);
        Assert.Equal(["second"], names);
    }

    [Fact]
    public async Task SyncKeepsRowsWhenProviderFails()
    {
        var cache = new InMemoryEmoteCatalogCache();
        var provider = new FakeEmoteProvider(
            EmoteProviderConstants.Ffz,
            () =>
                [
                    new ProviderEmote(
                        EmoteProviderConstants.Ffz,
                        EmoteProviderConstants.GlobalScope,
                        "1",
                        "cat",
                        0,
                        false,
                        false,
                        28,
                        28,
                        ["https://cdn.frankerfacez.com/emote/1/4"]
                    ),
                ]
        );
        var service = CreateService(cache, [provider]);
        Assert.True(await service.SyncProviderAsync(provider, Token));

        var failingProvider = new FakeEmoteProvider(
            EmoteProviderConstants.Ffz,
            () => throw new HttpRequestException("ffz down")
        );
        Assert.False(await service.SyncProviderAsync(failingProvider, Token));

        await using var db = await _factory.CreateDbContextAsync(Token);
        Assert.Equal("cat", (await db.Emotes.SingleAsync(Token)).Name);
        var state = await db.EmoteProviderStates.SingleAsync(Token);
        Assert.Contains("ffz down", state.LastError);
    }

    [Fact]
    public async Task SyncUpdatesExistingEmoteWhenMetadataAndImageChange()
    {
        var cache = new InMemoryEmoteCatalogCache();
        var current = new List<ProviderEmote>
        {
            new(
                EmoteProviderConstants.SevenTv,
                EmoteProviderConstants.ChannelScope,
                "e1",
                "oldName",
                0,
                true,
                true,
                28,
                28,
                ["https://cdn.7tv.app/emote/e1/4x.webp"]
            ),
        };
        var provider = new FakeEmoteProvider(EmoteProviderConstants.SevenTv, () => current);
        var downloads = 0;
        var downloader = new FakeEmoteImageDownloader
        {
            Handler = _ =>
            {
                downloads++;
                return downloads == 1
                    ? new DownloadedEmoteImage([1, 2, 3], "image/webp")
                    : new DownloadedEmoteImage([9, 8, 7], "image/png");
            },
        };
        var service = CreateService(cache, [provider], downloader);

        Assert.True(await service.SyncProviderAsync(provider, Token));
        current =
        [
            new(
                EmoteProviderConstants.SevenTv,
                EmoteProviderConstants.ChannelScope,
                "e1",
                "newName",
                2,
                false,
                false,
                56,
                56,
                ["https://cdn.7tv.app/emote/e1/4x.png"]
            ),
        ];
        Assert.True(await service.SyncProviderAsync(provider, Token));

        Assert.Equal(2, downloader.Calls);
        await using var db = await _factory.CreateDbContextAsync(Token);
        var row = await db.Emotes.SingleAsync(Token);
        Assert.Equal("newName", row.Name);
        Assert.Equal(2, row.Flags);
        Assert.False(row.Animated);
        Assert.False(row.ZeroWidth);
        Assert.Equal(56, row.Width);
        Assert.Equal(56, row.Height);
        Assert.Equal("image/png", row.ContentType);
        Assert.Equal([9, 8, 7], row.ImageBytes);
        var cached = cache.Images[InMemoryEmoteCatalogCache.Key("7tv", "channel", "e1")];
        Assert.Equal([9, 8, 7], cached.Bytes);
        Assert.Equal("image/png", cached.ContentType);
    }

    [Fact]
    public async Task SyncDueProvidersSkipsFreshAndRefreshesStale()
    {
        var cache = new InMemoryEmoteCatalogCache();
        var provider = new FakeEmoteProvider(EmoteProviderConstants.Bttv, () => []);
        var service = CreateService(cache, [provider]);

        await service.SyncDueProvidersAsync(Token);
        Assert.Equal(1, provider.FetchCount);

        await using (var db = await _factory.CreateDbContextAsync(Token))
        {
            var state = await db.EmoteProviderStates.SingleAsync(Token);
            state.LastSyncedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(Token);
        }

        await service.SyncDueProvidersAsync(Token);
        Assert.Equal(1, provider.FetchCount);

        await using (var db = await _factory.CreateDbContextAsync(Token))
        {
            var state = await db.EmoteProviderStates.SingleAsync(Token);
            state.LastSyncedAt = DateTime.UtcNow.AddDays(-2);
            await db.SaveChangesAsync(Token);
        }

        await service.SyncDueProvidersAsync(Token);
        Assert.Equal(2, provider.FetchCount);
    }

    [Fact]
    public async Task TokenAvailableTriggersRetryAfterFailedProviderSync()
    {
        var cache = new InMemoryEmoteCatalogCache();
        var notifier = new FakeTokenAvailabilityNotifier();
        var tokenAvailable = false;
        var provider = new FakeEmoteProvider(
            EmoteProviderConstants.Twitch,
            () =>
            {
                if (!tokenAvailable)
                {
                    throw new InvalidOperationException("Twitch access token is not available");
                }

                return
                [
                    new ProviderEmote(
                        EmoteProviderConstants.Twitch,
                        EmoteProviderConstants.GlobalScope,
                        "25",
                        "Kappa",
                        0,
                        false,
                        false,
                        null,
                        null,
                        ["https://static-cdn.jtvnw.net/emoticons/v2/25/default/dark/4.0"]
                    ),
                ];
            }
        );
        var service = CreateService(cache, [provider], tokenNotifier: notifier);

        await service.StartAsync(Token);
        try
        {
            await WaitUntilAsync(
                async () =>
                {
                    await using var db = await _factory.CreateDbContextAsync(Token);
                    var state = await db.EmoteProviderStates.FirstOrDefaultAsync(Token);
                    return state?.LastError is not null;
                },
                "initial sync failure is persisted"
            );
            Assert.Equal(1, provider.FetchCount);

            tokenAvailable = true;
            notifier.Notify();

            await WaitUntilAsync(
                async () =>
                {
                    await using var db = await _factory.CreateDbContextAsync(Token);
                    return await db.Emotes.AnyAsync(Token) && cache.Catalog is { Count: > 0 };
                },
                "emote catalog is synced after token becomes available"
            );
            Assert.Equal(2, provider.FetchCount);
            Assert.Contains("Kappa", cache.Catalog!.Select(entry => entry.Name));
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }

    private EmoteCatalogService CreateService(
        InMemoryEmoteCatalogCache cache,
        IEnumerable<IEmoteProviderClient> providers,
        FakeEmoteImageDownloader? downloader = null,
        FakeTokenAvailabilityNotifier? tokenNotifier = null
    ) =>
        new(
            _factory,
            providers,
            cache,
            downloader ?? new FakeEmoteImageDownloader(),
            NullLogger<EmoteCatalogService>.Instance,
            TimeProvider.System,
            tokenNotifier
        );

    private static async Task WaitUntilAsync(Func<Task<bool>> condition, string expectation)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(50, Token);
        }

        Assert.Fail($"Timed out waiting until {expectation}");
    }

    private async Task SeedLegacyAsync(params string[] names)
    {
        await using var db = await _factory.CreateDbContextAsync(Token);
        db.Emotes.RemoveRange(db.Emotes);
        db.SevenTvEmotes.RemoveRange(db.SevenTvEmotes);
        await db.SaveChangesAsync(Token);

        foreach (var name in names)
        {
            db.SevenTvEmotes.Add(new SevenTvEmote { Name = name, LoadedAt = DateTime.Now });
        }

        await db.SaveChangesAsync(Token);
    }
}
