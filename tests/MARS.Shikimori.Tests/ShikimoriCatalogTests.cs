using MARS.Shared.Kernel.Observability;
using MARS.Shikimori.Domain.Entities;
using MARS.Shikimori.Infrastructure.Data;
using MARS.Shikimori.Infrastructure.Persistence;
using MARS.Shikimori.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.Shikimori.Tests;

/// <summary>
/// Хранение выбранного на Shikimori — пункт W3, поверх живой PostgreSQL.
/// </summary>
/// <remarks>
/// Раньше здесь стоял SQLite in-memory с удерживаемым соединением. Upsert и
/// история выдачи проверяются на сервере, на котором сервис работает, и схема
/// берётся из миграций.
/// </remarks>
public class ShikimoriCatalogTests : IDisposable
{
    private readonly ShikimoriTestDbContextFactory _factory = new();
    private readonly Mock<IBusinessActivityLogger> _businessActivity = new();
    private readonly ShikimoriCatalog _catalog;

    public ShikimoriCatalogTests() =>
        _catalog = new ShikimoriCatalog(
            _factory,
            _businessActivity.Object,
            NullLogger<ShikimoriCatalog>.Instance
        );

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    private static MARS.Shikimori.Models.ShikimoriCharacterRef Character(
        string animeTitle = "Название аниме",
        string mangaTitle = "Название манги"
    ) =>
        new(
            42,
            "Naruto",
            "Наруто",
            "Описание",
            "https://shikimori.one/images/42/original.jpg",
            "/images/42/original.jpg",
            animeTitle,
            mangaTitle
        );

    [Fact]
    public async Task SaveCharacterAsync_StoresTheCharacter()
    {
        var ct = TestContext.Current.CancellationToken;

        var result = await _catalog.SaveCharacterAsync(Character(), ct);

        Assert.Equal(42, result.Id);
        Assert.Equal("Наруто", result.RussianName);

        await using var dbContext = _factory.CreateDbContext();
        var stored = await dbContext.Characters.SingleAsync(entity => entity.Id == 42, ct);

        Assert.Equal("Naruto", stored.Name);
        Assert.Equal("Описание", stored.Description);
        Assert.Equal("https://shikimori.one/images/42/original.jpg", stored.ImageUrl);
        _businessActivity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Category == "shikimori"
                        && activity.Action == "character-saved"
                        && activity.Outcome == BusinessActivityOutcome.Succeeded
                        && activity.SubjectId == "42"
                    )
                ),
            Times.Once
        );
    }

    /// <summary>
    /// Повторный запрос того же персонажа обновляет строку, а не плодит новые:
    /// иначе история разрасталась бы дублями на каждый запрос.
    /// </summary>
    [Fact]
    public async Task SaveCharacterAsync_UpdatesTheExistingRow()
    {
        var ct = TestContext.Current.CancellationToken;

        await _catalog.SaveCharacterAsync(Character(animeTitle: "Старое"), ct);
        await _catalog.SaveCharacterAsync(
            Character(animeTitle: "Новое") with
            {
                RussianName = "Наруто 2",
            },
            ct
        );

        await using var dbContext = _factory.CreateDbContext();
        var stored = await dbContext.Characters.SingleAsync(entity => entity.Id == 42, ct);

        Assert.Equal("Новое", stored.AnimeTitle);
        Assert.Equal("Наруто 2", stored.RussianName);
    }

    /// <summary>
    /// Ответ зрителя не должен зависеть от того, записалась ли история: сначала
    /// данные Shikimori, потом попытка их сохранить.
    /// </summary>
    [Fact]
    public async Task SaveCharacterAsync_ReturnsTheCharacter_EvenWhenStorageFails()
    {
        var activity = new Mock<IBusinessActivityLogger>();
        var catalog = new ShikimoriCatalog(
            new FailingDbContextFactory(),
            activity.Object,
            NullLogger<ShikimoriCatalog>.Instance
        );
        var ct = TestContext.Current.CancellationToken;

        var result = await catalog.SaveCharacterAsync(Character(), ct);

        Assert.Equal(42, result.Id);
        Assert.Equal("Naruto", result.Name);
        activity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(item =>
                        item.Action == "character-saved"
                        && item.Outcome == BusinessActivityOutcome.Failed
                    ),
                    It.IsAny<Exception>()
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task RecordPickAsync_KeepsTheHistoryOfWhatWasShown()
    {
        var ct = TestContext.Current.CancellationToken;

        await _catalog.RecordPickAsync(
            "anime",
            new MARS.Shikimori.Models.ShikimoriTitleRef(
                1,
                "Name",
                "Имя",
                2010,
                "https://shikimori.one/animes/1"
            ),
            ct
        );
        await _catalog.RecordPickAsync(
            "manga",
            new MARS.Shikimori.Models.ShikimoriTitleRef(
                2,
                "Name2",
                "Имя2",
                2011,
                "https://shikimori.one/mangas/2"
            ),
            ct
        );

        await using var dbContext = _factory.CreateDbContext();
        var picks = await dbContext.TitlePicks.OrderBy(pick => pick.Kind).ToListAsync(ct);

        Assert.Equal(2, picks.Count);
        Assert.Equal(["anime", "manga"], picks.Select(pick => pick.Kind));
        Assert.Equal(2010, picks[0].Year);
        _businessActivity.Verify(
            logger =>
                logger.Log(
                    It.Is<BusinessActivity>(activity =>
                        activity.Category == "shikimori"
                        && activity.Action == "title-picked"
                        && activity.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Exactly(2)
        );
    }

    [Fact]
    public async Task FindCharacterAsync_ReturnsNull_ForAnUnknownCharacter()
    {
        var ct = TestContext.Current.CancellationToken;

        Assert.Null(await _catalog.FindCharacterAsync(999, ct));
    }

    [Fact]
    public async Task FindCharacterAsync_ReturnsWhatWasSavedBefore()
    {
        var ct = TestContext.Current.CancellationToken;
        await _catalog.SaveCharacterAsync(Character(), ct);

        var result = await _catalog.FindCharacterAsync(42, ct);

        Assert.NotNull(result);
        Assert.Equal("Название аниме", result.AnimeTitle);
        Assert.Equal("Название манги", result.MangaTitle);
    }

    /// <summary>
    /// Отказ базы: каталог обязан сообщить о нём словом, а не пробросить
    /// исключение наружу — вызывающий это фоновая выдача.
    /// </summary>
    private sealed class FailingDbContextFactory : IDbContextFactory<ShikimoriDbContext>
    {
        public ShikimoriDbContext CreateDbContext() =>
            throw new InvalidOperationException("БД недоступна");

        public Task<ShikimoriDbContext> CreateDbContextAsync(
            CancellationToken cancellationToken = default
        ) => throw new InvalidOperationException("БД недоступна");
    }
}
