using MARS.Platform.Infrastructure.Grpc;
using MARS.Platform.Infrastructure.Grpc.Shikimori;
using MARS.Platform.Infrastructure.Http;
using MARS.Shared.Kernel.Concurrency;
using MARS.Shared.Kernel.Observability;
using MARS.WaifuGacha.Domain.Entities;
using MARS.WaifuGacha.Infrastructure.Postgres.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.WaifuGacha.Tests.Services;

/// <summary>
/// Свадьба и развод.
///
/// Размоножение ищет мужа по <c>ILike</c> — это relational-only запрос, поэтому
/// проверяется на SQLite: на провайдере InMemory он упал бы, и развод по нику
/// остался бы непроверенным.
///
/// Проверяется именно порядок: новенькому отказывают, занятая вайфу отказывают,
/// а женитьба на своей вайфу повторно не проходит.
/// </summary>
public class MergeWaifuServiceTests : IDisposable
{
    private readonly WaifuTestDbContextFactory _factory = new();
    private readonly Mock<IBusinessActivityLogger> _businessActivity = new();
    private readonly MergeWaifuService _service;

    public MergeWaifuServiceTests()
    {
        var shikimoriApi = Mock.Of<IShikimoriApi>();
        var grpcClient = new Mock<IMarsGrpcClient>();
        grpcClient.SetupGet(client => client.Shikimori).Returns(shikimoriApi);

        var helper = new WaifuRollEnsurenceService(
            NullLogger<WaifuRollEnsurenceService>.Instance,
            grpcClient.Object,
            _factory
        );
        var roll = new WaifuRollService(
            _factory,
            NullLogger<WaifuRollService>.Instance,
            Mock.Of<IBusinessActivityLogger>(),
            helper,
            new KeyedAsyncLock(),
            new RollCooldownConfigurationService(
                _factory,
                NullLogger<RollCooldownConfigurationService>.Instance
            )
        );

        _service = new MergeWaifuService(_factory, roll, helper, _businessActivity.Object);
    }

    public void Dispose()
    {
        _service.Dispose();
        _factory.Dispose();
    }

    /// <summary>
    /// Новенький получить вайфу не может: сначала нужно выиграть ролл, за это и
    /// существует отказ с объяснением.
    /// </summary>
    [Fact]
    public async Task NewcomerCannotMerge()
    {
        var result = await _service.MergeWaifuAsync("123456789");

        Assert.False(result.Success);
        Assert.Contains("новенький", result.ErrorMessage);
    }

    [Fact]
    public async Task MarriedHostGetsWaifuBack()
    {
        await SeedAsync(isPrivated: true, waifuIsPrivated: true);

        var result = await _service.MergeWaifuAsync("123456789");

        Assert.True(result.Success);
        Assert.False(result.Result!.IsNewMarriage);
        Assert.Equal("waifu-1", result.Result.Waifu!.ShikiId);
    }

    /// <summary>
    /// Вайфу, на которую уже поженились, взять нельзя: сообщение об этом
    /// отличается от «не найдена», чтобы игрок понял причину.
    /// </summary>
    [Fact]
    public async Task TakenWaifuIsRejected()
    {
        await SeedAsync(isPrivated: false, waifuIsPrivated: true);

        var result = await _service.MergeWaifuAsync("123456789");

        Assert.False(result.Success);
        _businessActivity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "waifu"
                        && entry.Action == "waifu-married"
                        && entry.Outcome == BusinessActivityOutcome.Rejected
                    )
                ),
            Times.Once
        );
    }

    [Fact]
    public async Task MissingWaifuIsReported()
    {
        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        db.Husbands.Add(
            new Husband
            {
                TwitchId = "123456789",
                WaifuRollId = "отсутствует",
                HusbandGreetings = new HusbandAutoHello { HusbandId = "123456789" },
                HusbandCoolDown = new HusbandCoolDown { HusbandId = "123456789" },
            }
        );
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var result = await _service.MergeWaifuAsync("123456789");

        Assert.False(result.Success);
    }

    /// <summary>
    /// Развод по нику идёт через <c>EF.Functions.ILike</c> — расширение Npgsql,
    /// которое SQLite и InMemory перевести не могут. Проверять его можно только
    /// на живой PostgreSQL, поэтому класс работает на ней, а не на обходном
    /// провайдере: иначе путь молча остался бы непроверенным.
    /// </summary>
    [Fact]
    public async Task UnmergeByNicknameFreesWaifu()
    {
        await SeedAsync(isPrivated: true, waifuIsPrivated: true);

        var result = await _service.UnmergeAsync("3456");

        Assert.True(result.Success);
        Assert.False(result.Result!.Waifu!.IsPrivated);
        Assert.False(result.Result.Host!.IsPrivated);
        _businessActivity.Verify(
            activity =>
                activity.Log(
                    It.Is<BusinessActivity>(entry =>
                        entry.Category == "waifu"
                        && entry.Action == "waifu-divorced"
                        && entry.Outcome == BusinessActivityOutcome.Succeeded
                    )
                ),
            Times.Once
        );
    }

    /// <summary>
    /// Развод по нику, которому никто не соответствует, ничего не меняет и
    /// говорит об этом: иначе команда рапортовала бы об успехе в пустоту.
    /// </summary>
    [Fact]
    public async Task UnmergeByUnknownNicknameFails()
    {
        await SeedAsync(isPrivated: true, waifuIsPrivated: true);

        var result = await _service.UnmergeAsync("не-такой-ник");

        Assert.False(result.Success);
    }

    [Fact]
    public async Task UnmergeByIdFreesWaifu()
    {
        await SeedAsync(isPrivated: true, waifuIsPrivated: true);

        var result = await _service.UnmergeByIdAsync(123456789);

        Assert.True(result.Success);
        Assert.False(result.Result!.Waifu!.IsPrivated);
        Assert.False(result.Result.Host!.IsPrivated);
    }

    [Fact]
    public async Task UnmergeOfUnknownIdFails()
    {
        await SeedAsync(isPrivated: true, waifuIsPrivated: true);

        var result = await _service.UnmergeByIdAsync(1);

        Assert.False(result.Success);
    }

    private async Task SeedAsync(bool isPrivated, bool waifuIsPrivated)
    {
        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        db.Waifus.Add(
            new Waifu
            {
                ShikiId = "waifu-1",
                Name = "Аква",
                ImageUrl = "https://example.org/a.png",
                IsPrivated = waifuIsPrivated,
            }
        );
        db.Husbands.Add(
            new Husband
            {
                TwitchId = "123456789",
                IsPrivated = isPrivated,
                WaifuRollId = "waifu-1",
                WaifuBrideId = "waifu-1",
                WhenPrivated = DateTime.UtcNow,
                HusbandGreetings = new HusbandAutoHello { HusbandId = "123456789" },
                HusbandCoolDown = new HusbandCoolDown { HusbandId = "123456789" },
            }
        );

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
