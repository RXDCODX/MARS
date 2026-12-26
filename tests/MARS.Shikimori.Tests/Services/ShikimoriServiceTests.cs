using MARS.Shared.Contracts.Models;
using MARS.Shared.Kernel;
using MARS.Shikimori.Application.Configuration;
using MARS.Shikimori.Application.Models;
using MARS.Shikimori.Application.Ports;
using MARS.Shikimori.Application.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MARS.Shikimori.Tests.Services;

/// <summary>
/// Единственный владелец клиента Shikimori: перевод ответа в доменные ссылки.
///
/// Проверяется то, ради чего класс и написан: наружу уходит абсолютная ссылка и
/// русское название, для аниме выбирается основное произведение, для манги —
/// самое короткое название. Настоящий клиент уходит в сеть и подменён фейком.
/// </summary>
public class ShikimoriServiceTests
{
    private readonly StubClient _client = new();
    private readonly StubRateLimiter _limiter = new();
    private readonly ShikimoriService _service;

    public ShikimoriServiceTests() =>
        _service = new ShikimoriService(
            NullLogger<ShikimoriService>.Instance,
            Options.Create(new ShikimoriSettings { ShikimoriSite = "https://shikimori.one" }),
            _limiter,
            _client
        );

    [Fact]
    public async Task AnimeUrlIsAbsolute()
    {
        _client.Anime = new AnimeRef(123, "Наруто", "Наруто", 2002);

        var anime = await _service.GetRandomAnimeAsync(TestContext.Current.CancellationToken);

        Assert.Equal("https://shikimori.one/animes/123", anime!.Url);
    }

    [Fact]
    public async Task RussianNameIsPreferred()
    {
        _client.Anime = new AnimeRef(1, "Kimetsu", "Кимэцу", 2019);

        var anime = await _service.GetRandomAnimeAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Кимэцу", anime!.RussianName);
    }

    [Fact]
    public async Task MissingAnimeYieldsNull()
    {
        _client.Anime = null;

        Assert.Null(await _service.GetRandomAnimeAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task MangaUrlIsAbsolute()
    {
        _client.Manga = new MangaRef(77, "Berserk", "Берсерк", 1989);

        var manga = await _service.GetRandomMangaAsync(TestContext.Current.CancellationToken);

        Assert.Equal("https://shikimori.one/mangas/77", manga!.Url);
    }

    [Fact]
    public async Task MissingMangaYieldsNull()
    {
        Assert.Null(await _service.GetRandomMangaAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// Рейт-лимит запрашивается до похода в Shikimori: без этого сервис упирался
    /// бы в лимит запросов и получал 429.
    /// </summary>
    [Fact]
    public async Task RateLimiterIsWaitedBeforeEachCall()
    {
        _client.Anime = new AnimeRef(1, "A", "A", 2000);
        _client.Manga = new MangaRef(1, "M", "M", 2000);

        await _service.GetRandomAnimeAsync(TestContext.Current.CancellationToken);
        await _service.GetRandomMangaAsync(TestContext.Current.CancellationToken);
        await _service.GetCharacterAsync(1, TestContext.Current.CancellationToken);

        Assert.Equal(3, _limiter.Calls);
    }

    /// <summary>
    /// Кейс Хатикудзи: у персонажа несколько работ, среди них короткое она и
    /// PV, но основным должен стать самый ранний TV-сезон.
    /// </summary>
    [Fact]
    public async Task CharacterUsesEarliestTvSeasonTitle()
    {
        _client.Character = new CharacterDetails(
            42,
            "Хатикудзи Мэй",
            "Хатикудзи Мэй",
            "описание",
            "https://shikimori.one/images/42.jpg",
            [
                new ShikimoriAnimeWork(
                    "Истории Коёми",
                    "ona",
                    new DateTimeOffset(2016, 1, 1, 0, 0, 0, TimeSpan.Zero)
                ),
                new ShikimoriAnimeWork(
                    "Тизер",
                    "pv",
                    new DateTimeOffset(2008, 1, 1, 0, 0, 0, TimeSpan.Zero)
                ),
                new ShikimoriAnimeWork(
                    "Девочка-волшебница Мадока★Волшебный фильм 3: История восстания",
                    "movie",
                    new DateTimeOffset(2013, 10, 26, 0, 0, 0, TimeSpan.Zero)
                ),
                new ShikimoriAnimeWork(
                    "Истории монстров",
                    "tv",
                    new DateTimeOffset(2009, 7, 3, 0, 0, 0, TimeSpan.Zero)
                ),
                new ShikimoriAnimeWork(
                    "Истории подделок",
                    "tv",
                    new DateTimeOffset(2009, 9, 1, 0, 0, 0, TimeSpan.Zero)
                ),
            ],
            ["Истории монстров"]
        );

        var character = await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken);

        Assert.Equal("Истории монстров", character!.AnimeTitle);
        Assert.Equal("Истории монстров", character.MangaTitle);
    }

    [Fact]
    public async Task CharacterWithoutTvUsesEarliestNonPvTitle()
    {
        _client.Character = new CharacterDetails(
            42,
            "X",
            null,
            null,
            null,
            [
                new ShikimoriAnimeWork(
                    "Тизер",
                    "pv",
                    new DateTimeOffset(2008, 1, 1, 0, 0, 0, TimeSpan.Zero)
                ),
                new ShikimoriAnimeWork("Спешл", "tv_special", null),
                new ShikimoriAnimeWork(
                    "Фильм",
                    "movie",
                    new DateTimeOffset(2013, 10, 26, 0, 0, 0, TimeSpan.Zero)
                ),
                new ShikimoriAnimeWork(
                    "Истории Коёми",
                    "ona",
                    new DateTimeOffset(2016, 1, 1, 0, 0, 0, TimeSpan.Zero)
                ),
            ],
            []
        );

        var character = await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken);

        Assert.Equal("Фильм", character!.AnimeTitle);
    }

    [Fact]
    public async Task CharacterWithOnlyPvFallsBackToShortestTitle()
    {
        _client.Character = new CharacterDetails(
            42,
            "X",
            null,
            null,
            null,
            [
                new ShikimoriAnimeWork(
                    "Очень длинное название",
                    "pv",
                    new DateTimeOffset(2008, 1, 1, 0, 0, 0, TimeSpan.Zero)
                ),
                new ShikimoriAnimeWork(
                    "Тизер",
                    "pv",
                    new DateTimeOffset(2009, 1, 1, 0, 0, 0, TimeSpan.Zero)
                ),
            ],
            []
        );

        var character = await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken);

        Assert.Equal("Тизер", character!.AnimeTitle);
    }

    /// <summary>
    /// Пустой тип работы не считается PV: такая работа участвует в выборе по дате.
    /// </summary>
    [Fact]
    public async Task CharacterWithEmptyKindUsesEarliestTitle()
    {
        _client.Character = new CharacterDetails(
            42,
            "X",
            null,
            null,
            null,
            [
                new ShikimoriAnimeWork(
                    "Позднее",
                    "",
                    new DateTimeOffset(2015, 1, 1, 0, 0, 0, TimeSpan.Zero)
                ),
                new ShikimoriAnimeWork(
                    "Раннее",
                    null,
                    new DateTimeOffset(2010, 1, 1, 0, 0, 0, TimeSpan.Zero)
                ),
            ],
            []
        );

        var character = await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken);

        Assert.Equal("Раннее", character!.AnimeTitle);
    }

    /// <summary>
    /// При равных датах TV-сезонов выбор детерминирован: берётся более короткое
    /// название, а при равной длине — ординально первое.
    /// </summary>
    [Fact]
    public async Task CharacterWithEqualTvDatesUsesDeterministicTieBreak()
    {
        var airedOn = new DateTimeOffset(2009, 7, 3, 0, 0, 0, TimeSpan.Zero);
        _client.Character = new CharacterDetails(
            42,
            "X",
            null,
            null,
            null,
            [
                new ShikimoriAnimeWork("Длинное название сезона", "tv", airedOn),
                new ShikimoriAnimeWork("Короткий", "tv", airedOn),
            ],
            []
        );

        var first = await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken);
        var second = await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken);

        Assert.Equal("Короткий", first!.AnimeTitle);
        Assert.Equal(first.AnimeTitle, second!.AnimeTitle);
    }

    [Fact]
    public async Task CharacterWithDatedTvPrefersItOverUndatedTv()
    {
        _client.Character = new CharacterDetails(
            42,
            "X",
            null,
            null,
            null,
            [
                new ShikimoriAnimeWork("Без даты", "tv", null),
                new ShikimoriAnimeWork(
                    "С датой",
                    "tv",
                    new DateTimeOffset(2009, 7, 3, 0, 0, 0, TimeSpan.Zero)
                ),
            ],
            []
        );

        var character = await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken);

        Assert.Equal("С датой", character!.AnimeTitle);
    }

    /// <summary>
    /// TV без даты всё равно остаётся TV и важнее любого не-TV произведения.
    /// </summary>
    [Fact]
    public async Task CharacterWithOnlyUndatedTvStillUsesTvTitle()
    {
        _client.Character = new CharacterDetails(
            42,
            "X",
            null,
            null,
            null,
            [
                new ShikimoriAnimeWork(
                    "Фильм",
                    "movie",
                    new DateTimeOffset(2010, 1, 1, 0, 0, 0, TimeSpan.Zero)
                ),
                new ShikimoriAnimeWork("Сезон без даты", "tv", null),
            ],
            []
        );

        var character = await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken);

        Assert.Equal("Сезон без даты", character!.AnimeTitle);
    }

    [Fact]
    public async Task CharacterSkipsBlankAnimeTitles()
    {
        _client.Character = new CharacterDetails(
            42,
            "X",
            null,
            null,
            null,
            [
                new ShikimoriAnimeWork(
                    "",
                    "tv",
                    new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero)
                ),
                new ShikimoriAnimeWork(
                    "   ",
                    "tv",
                    new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero)
                ),
                new ShikimoriAnimeWork(
                    "Второй сезон",
                    "tv",
                    new DateTimeOffset(2005, 1, 1, 0, 0, 0, TimeSpan.Zero)
                ),
            ],
            []
        );

        var character = await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken);

        Assert.Equal("Второй сезон", character!.AnimeTitle);
    }

    [Fact]
    public async Task CharacterWithOnlyBlankAnimeTitlesYieldsNull()
    {
        _client.Character = new CharacterDetails(
            42,
            "X",
            null,
            null,
            null,
            [new ShikimoriAnimeWork(null, "tv", null), new ShikimoriAnimeWork(" ", "movie", null)],
            []
        );

        var character = await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken);

        Assert.Null(character!.AnimeTitle);
    }

    [Fact]
    public async Task CharacterUsesShortestMangaTitle()
    {
        _client.Character = new CharacterDetails(
            42,
            "X",
            null,
            null,
            null,
            [],
            ["Длинное название манги", "Короткое"]
        );

        var character = await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken);

        Assert.Null(character!.AnimeTitle);
        Assert.Equal("Короткое", character.MangaTitle);
    }

    [Fact]
    public async Task CharacterWithoutTitlesYieldsEmptyNames()
    {
        _client.Character = new CharacterDetails(42, "X", null, null, null, [], []);

        var character = await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken);

        Assert.Null(character!.AnimeTitle);
        Assert.Null(character.MangaTitle);
    }

    [Fact]
    public async Task CharacterImageUrlIsAbsolute()
    {
        _client.Character = new CharacterDetails(42, "X", null, null, "/images/42.jpg", [], []);

        var character = await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken);

        Assert.Equal("https://shikimori.one/images/42.jpg", character!.ImageUrl);
    }

    /// <summary>
    /// Неположительный id не доходит до клиента: это ошибка запроса, а не отказ
    /// внешнего сервиса, и рейт-лимит на неё тратить незачем.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task NonPositiveCharacterIdIsNotRequested(long id)
    {
        _client.Character = new CharacterDetails(1, "X", null, null, null, [], []);

        Assert.Null(await _service.GetCharacterAsync(id, TestContext.Current.CancellationToken));
        Assert.Equal(0, _limiter.Calls);
    }

    [Fact]
    public async Task MissingCharacterYieldsNull()
    {
        Assert.Null(await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// Отказ Shikimori не выходит наружу: метод возвращает null, и вызывающий
    /// отдаст конверт с сообщением, а не HTTP 500.
    /// </summary>
    [Fact]
    public async Task UnavailableShikimoriYieldsNull()
    {
        _client.Failure = new HttpRequestException("Shikimori недоступен");

        Assert.Null(await _service.GetRandomAnimeAsync(TestContext.Current.CancellationToken));
        Assert.Null(await _service.GetRandomMangaAsync(TestContext.Current.CancellationToken));
        Assert.Null(await _service.GetCharacterAsync(42, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void RateLimiterInfoIsPassedToAdminPanel()
    {
        _limiter.Info = new RateLimiterInfo
        {
            AvailablePerSecond = 2,
            AvailablePerMinute = 30,
            TimeToResetSecond = TimeSpan.FromSeconds(1.5),
            TimeToResetMinute = TimeSpan.FromMinutes(2),
        };

        var info = _service.GetRateLimiterInfo();

        Assert.Equal(2, info.AvailablePerSecond);
        Assert.Equal(30, info.AvailablePerMinute);
        Assert.Equal(1.5, info.SecondsToResetSecondWindow);
    }

    /// <summary>
    /// Фейк клиента вместо ShikimoriSharp: сети в тесте быть не должно, а
    /// проверяется перевод ответа, а не доступность внешнего API.
    /// </summary>
    private sealed class StubClient : IShikimoriClient
    {
        public AnimeRef? Anime { get; set; }

        public MangaRef? Manga { get; set; }

        public CharacterDetails? Character { get; set; }

        public Exception? Failure { get; set; }

        public Task<AnimeRef?> GetRandomAnimeAsync(
            int minimumScore,
            CancellationToken cancellationToken = default
        ) => Failure is null ? Task.FromResult(Anime) : Task.FromException<AnimeRef?>(Failure);

        public Task<MangaRef?> GetRandomMangaAsync(
            int minimumScore,
            CancellationToken cancellationToken = default
        ) => Failure is null ? Task.FromResult(Manga) : Task.FromException<MangaRef?>(Failure);

        public Task<CharacterDetails?> GetCharacterAsync(
            long id,
            CancellationToken cancellationToken = default
        ) =>
            Failure is null
                ? Task.FromResult(Character)
                : Task.FromException<CharacterDetails?>(Failure);
    }

    private sealed class StubRateLimiter : IShikimoriRateLimiter
    {
        public int Calls { get; private set; }

        public RateLimiterInfo Info { get; set; } = new();

        public Task<bool> TryAcquireAsync()
        {
            Calls++;

            return Task.FromResult(true);
        }

        public Task WaitForSlotAsync(CancellationToken cancellationToken = default)
        {
            Calls++;

            return Task.CompletedTask;
        }

        public RateLimiterInfo GetInfo() => Info;
    }
}
