using MARS.TestKit;
using MARS.WaifuGacha.Domain.Entities;
using MARS.WaifuGacha.Host.Controllers;
using MARS.WaifuGacha.Infrastructure.Postgres.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.WaifuGacha.Tests.Controllers;

/// <summary>
/// Адреса картинок в ответах контроллера ролла.
///
/// В базе картинка хранится относительным путём, а браузер открывает её напрямую:
/// без префикса сайта карточка получала бы 404 и оставалась пустой. Тест идёт
/// через настоящий контроллер и базу, чтобы проверить именно ответ клиенту, а не
/// отдельный статический помощник.
/// </summary>
public class WaifuRollControllerImageUrlTests : IDisposable
{
    private const string Site = "https://shikimori.io";
    private const string RelativeImage = "/system/characters/original/t-img.jpg?1712610855";

    private readonly WaifuTestDbContextFactory _factory = new();

    [Fact]
    public async Task GetAllWaifusReturnsAbsoluteImageUrl()
    {
        await SeedAsync("t-img-url", RelativeImage);

        var waifus = await GetAllWaifus();

        var waifu = Assert.Single(waifus, w => w.ShikiId == "t-img-url");
        Assert.Equal(Site + RelativeImage, waifu.ImageUrl);
    }

    /// <summary>
    /// Повторная выдача не приклеивает сайт к уже абсолютному адресу: иначе
    /// картинка ломалась бы видом <c>https://shikimori.iohttps://shikimori.io/...</c>.
    /// </summary>
    [Fact]
    public async Task GetAllWaifusDoesNotDuplicateAbsoluteImageUrl()
    {
        await SeedAsync("t-img-url", Site + RelativeImage);

        var waifus = await GetAllWaifus();

        var waifu = Assert.Single(waifus, w => w.ShikiId == "t-img-url");
        Assert.Equal(Site + RelativeImage, waifu.ImageUrl);
    }

    [Fact]
    public async Task GetWaifuReturnsAbsoluteImageUrl()
    {
        await SeedAsync("t-img-url", RelativeImage);

        var waifu = await GetWaifu("t-img-url");

        Assert.NotNull(waifu);
        Assert.Equal(Site + RelativeImage, waifu.ImageUrl);
    }

    [Fact]
    public async Task GetWaifuDoesNotDuplicateAbsoluteImageUrl()
    {
        await SeedAsync("t-img-url", Site + RelativeImage);

        var waifu = await GetWaifu("t-img-url");

        Assert.NotNull(waifu);
        Assert.Equal(Site + RelativeImage, waifu.ImageUrl);
    }

    /// <summary>
    /// MARS.Shikimori хранит картинки абсолютными адресами своего домена
    /// (shikimori.one), а сайт шлюза — shikimori.io. Чужой абсолютный адрес
    /// обязан оставаться нетронутым: склейка с префиксом ломала картинку.
    /// </summary>
    [Fact]
    public async Task GetAllWaifusKeepsForeignAbsoluteImageUrl()
    {
        const string foreignImage = "https://shikimori.one/system/characters/original/t-img.jpg";
        await SeedAsync("t-img-url", foreignImage);

        var waifus = await GetAllWaifus();

        var waifu = Assert.Single(waifus, w => w.ShikiId == "t-img-url");
        Assert.Equal(foreignImage, waifu.ImageUrl);
    }

    /// <summary>
    /// Protocol-relative адрес тоже абсолютен по смыслу: браузер сам подставит
    /// схему, а префикс сайта превратил бы его в мусор.
    /// </summary>
    [Fact]
    public async Task GetAllWaifusKeepsProtocolRelativeImageUrl()
    {
        const string protocolRelativeImage = "//shikimori.one/system/characters/original/t-img.jpg";
        await SeedAsync("t-img-url", protocolRelativeImage);

        var waifus = await GetAllWaifus();

        var waifu = Assert.Single(waifus, w => w.ShikiId == "t-img-url");
        Assert.Equal(protocolRelativeImage, waifu.ImageUrl);
    }

    /// <summary>
    /// Относительный путь префиксуется ровно один раз: лишний или потерянный
    /// слэш на стыке дал бы битый адрес.
    /// </summary>
    [Fact]
    public async Task GetWaifuPrefixesRelativeImageUrlExactlyOnce()
    {
        await SeedAsync("t-img-url", RelativeImage);

        var waifu = await GetWaifu("t-img-url");

        Assert.NotNull(waifu);
        Assert.Equal(Site + RelativeImage, waifu.ImageUrl);
        Assert.DoesNotContain("//system", waifu.ImageUrl);
    }

    [Fact]
    public async Task EmptyImageUrlStaysEmpty()
    {
        await SeedAsync("t-img-url", string.Empty);

        var waifu = await GetWaifu("t-img-url");

        Assert.NotNull(waifu);
        Assert.Equal(string.Empty, waifu.ImageUrl);
    }

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task SeedAsync(string shikiId, string imageUrl)
    {
        await using var db = await _factory.CreateDbContextAsync(Token);
        db.Waifus.Add(
            new Waifu
            {
                ShikiId = shikiId,
                Name = "Аква",
                ImageUrl = imageUrl,
            }
        );

        await db.SaveChangesAsync(Token);
    }

    private async Task<List<WaifuDto>> GetAllWaifus()
    {
        var action = await CreateController().GetAllWaifus(Token);
        var objectResult = Assert.IsType<OkObjectResult>(action.Result);

        return Assert.IsType<OperationResult<List<WaifuDto>>>(objectResult.Value).Result!;
    }

    private async Task<WaifuDto?> GetWaifu(string shikiId)
    {
        var action = await CreateController().GetWaifu(shikiId, Token);
        var objectResult = Assert.IsType<OkObjectResult>(action.Result);

        return Assert.IsType<OperationResult<WaifuDto?>>(objectResult.Value).Result;
    }

    private WaifuRollController CreateController() =>
        new(
            _factory,
            new MutableOptionsMonitor<ShikimoriSiteOptions>(
                new ShikimoriSiteOptions { ShikimoriSite = Site }
            ),
            ControllerMergeWaifuServiceFactory.Create(_factory),
            NullLogger<WaifuRollController>.Instance
        );

    private static CancellationToken Token => TestContext.Current.CancellationToken;
}
