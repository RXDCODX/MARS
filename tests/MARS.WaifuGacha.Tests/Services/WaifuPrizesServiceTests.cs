using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel;
using MARS.TestKit;
using MARS.WaifuGacha.Domain.Entities;
using MARS.WaifuGacha.Infrastructure.Postgres.Configuration;
using MARS.WaifuGacha.Infrastructure.Postgres.Data;
using MARS.WaifuGacha.Infrastructure.Postgres.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.WaifuGacha.Tests.Services;

/// <summary>
/// Призы вайфу для оверлея.
///
/// Список собирается постранично из всех вайфу. Проверяется, что в призы попадают
/// все записи и что картинка ведёт на сайт: без этого в оверлее были бы пустые
/// плитки.
/// </summary>
public class WaifuPrizesServiceTests
{
    private readonly WaifuTestDbContextFactory _factory = new();

    public WaifuPrizesServiceTests()
    {
        using (var cleanup = _factory.CreateDbContext())
        {
            cleanup.Waifus.RemoveRange(cleanup.Waifus);
            cleanup.SaveChanges();
        }
    }

    /// <summary>
    /// Сайт из конфигурации не должен давать две косые черты в конце: картинка была бы
    /// не найдена.
    /// </summary>
    [Fact]
    public async Task ImageUrlIsAbsolute()
    {
        await SeedAsync("shiki-1", "Аяка", "/images/aya.png");
        await SeedAsync("shiki-2", "Мику", "images/miku.png");

        var result = await Create("https://shikimori.tk")
            .GetWaifuPrizesAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal(
            ["https://shikimori.tk/images/aya.png", "https://shikimori.tk/images/miku.png"],
            result.Result!.Select(prize => prize.Image).Order()
        );
    }

    /// <summary>
    /// Лишняя черта в настройке сайта не дублируется в ссылке.
    /// </summary>
    [Fact]
    public async Task TrailingSlashIsNotDuplicated()
    {
        await SeedAsync("shiki-1", "Аяка", "/images/aya.png");

        var result = await Create("https://shikimori.tk/")
            .GetWaifuPrizesAsync(TestContext.Current.CancellationToken);

        Assert.Equal("https://shikimori.tk/images/aya.png", result.Result!.Single().Image);
    }

    [Fact]
    public async Task NameBecomesPrizeText()
    {
        await SeedAsync("shiki-1", "Аяка", "/images/aya.png");

        var result = await Create("https://shikimori.tk")
            .GetWaifuPrizesAsync(TestContext.Current.CancellationToken);

        var prize = result.Result!.Single();
        Assert.Equal("Аяка", prize.Text);
        Assert.Equal("shiki-1", prize.Id);
    }

    /// <summary>
    /// Пустая база даёт пустой список, а не ошибку: оверлей показывает «призов нет».
    /// </summary>
    [Fact]
    public async Task EmptyDatabaseYieldsEmptyList()
    {
        var result = await Create("https://shikimori.tk")
            .GetWaifuPrizesAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Empty(result.Result!);
    }

    /// <summary>
    /// Ошибка базы возвращается как отказ с текстом, а не бросается наружу: список
    /// призов — украшение, а не причина уронить сервис.
    /// </summary>
    [Fact]
    public async Task DatabaseFailureIsReportedAsFailure()
    {
        var service = new WaifuPrizesService(
            new FailingFactory(),
            new MutableOptionsMonitor<ShikimoriSiteOptions>(
                new ShikimoriSiteOptions { ShikimoriSite = "https://shikimori.tk" }
            ),
            NullLogger<WaifuPrizesService>.Instance
        );

        var result = await service.GetWaifuPrizesAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.NotNull(result.ErrorMessage);
    }

    /// <summary>
    /// Адрес сайта не запоминается конструктором: после смены значения в
    /// мониторе опций следующие призы уже ведут на новый сайт.
    /// </summary>
    [Fact]
    public async Task SiteChangeIsObservedWithoutRestart()
    {
        await SeedAsync("shiki-1", "Аяка", "/images/aya.png");
        var monitor = new MutableOptionsMonitor<ShikimoriSiteOptions>(
            new ShikimoriSiteOptions { ShikimoriSite = "https://one.example" }
        );
        var service = new WaifuPrizesService(
            _factory,
            monitor,
            NullLogger<WaifuPrizesService>.Instance
        );

        var before = await service.GetWaifuPrizesAsync(Token);
        monitor.Set(new ShikimoriSiteOptions { ShikimoriSite = "https://two.example" });
        var after = await service.GetWaifuPrizesAsync(Token);

        Assert.Equal("https://one.example/images/aya.png", before.Result!.Single().Image);
        Assert.Equal("https://two.example/images/aya.png", after.Result!.Single().Image);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private WaifuPrizesService Create(string site) =>
        new(
            _factory,
            new MutableOptionsMonitor<ShikimoriSiteOptions>(
                new ShikimoriSiteOptions { ShikimoriSite = site }
            ),
            NullLogger<WaifuPrizesService>.Instance
        );

    private async Task SeedAsync(string shikiId, string name, string imageUrl)
    {
        await using var db = await _factory.CreateDbContextAsync(Token);
        db.Waifus.Add(
            new Waifu
            {
                ShikiId = shikiId,
                Name = name,
                ImageUrl = imageUrl,
            }
        );
        await db.SaveChangesAsync(Token);
    }

    private sealed class FailingFactory : IDbContextFactory<WaifuDbContext>
    {
        public WaifuDbContext CreateDbContext() =>
            throw new InvalidOperationException("база недоступна");

        public Task<WaifuDbContext> CreateDbContextAsync(
            CancellationToken cancellationToken = default
        ) => throw new InvalidOperationException("база недоступна");
    }
}
