using MARS.Shared.Constants.WaifuGacha;
using MARS.Shared.Kernel.Concurrency;
using MARS.WaifuGacha.Domain.Entities;
using MARS.WaifuGacha.Infrastructure.Postgres.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MARS.WaifuGacha.Tests.Services;

/// <summary>
/// Кулдауны роллов из <c>waifu.WaifuGachaRootState</c>.
///
/// Сервис нужен из-за исторической ошибки: ключи кулдаунов завёл MARS.Admin в
/// своей схеме, WaifuGacha их не видел и всегда возвращал зашитые 20 минут.
/// Проверяется и зашивка, и чтение значения из базы.
/// </summary>
public class RollCooldownConfigurationServiceTests
{
    private readonly WaifuTestDbContextFactory _factory = new();
    private readonly RollCooldownConfigurationService _service = new(
        new WaifuTestDbContextFactory(),
        NullLogger<RollCooldownConfigurationService>.Instance
    );

    public RollCooldownConfigurationServiceTests() =>
        _service = new(_factory, NullLogger<RollCooldownConfigurationService>.Instance);

    [Fact]
    public async Task MissingConfigurationFallsBackToTwentyMinutes()
    {
        var cooldown = await _service.GetCooldownAsync(
            WaifuGachaRootStateKeysConstants.WaifuRollType,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(TimeSpan.FromMinutes(20), cooldown);
    }

    [Fact]
    public async Task ConfiguredValueIsRead()
    {
        await SeedAsync(WaifuGachaRootStateKeysConstants.FumoRollCooldownMinutes, "45");

        var cooldown = await _service.GetCooldownAsync(
            WaifuGachaRootStateKeysConstants.FumoRollType,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(TimeSpan.FromMinutes(45), cooldown);
    }

    /// <summary>
    /// Ноль и мусор в значении игнорируются: нулевой кулдаун превращал бы ролл
    /// в спам, а значение не из числа вообще не должно доходить до таймера.
    /// </summary>
    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("не число")]
    [InlineData("")]
    public async Task UnusableValuesFallBackToDefault(string value)
    {
        await SeedAsync(WaifuGachaRootStateKeysConstants.MikuRollCooldownMinutes, value);

        var cooldown = await _service.GetCooldownAsync(
            WaifuGachaRootStateKeysConstants.MikuRollType,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(TimeSpan.FromMinutes(20), cooldown);
    }

    /// <summary>
    /// Неизвестный тип ролла читает ключ вайфу: новая разновидность ролла не
    /// должна ломать существующий дефолт.
    /// </summary>
    [Fact]
    public async Task UnknownRollTypeUsesWaifuKey()
    {
        await SeedAsync(WaifuGachaRootStateKeysConstants.WaifuRollCooldownMinutes, "7");

        var cooldown = await _service.GetCooldownAsync(
            "что-то новое",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(TimeSpan.FromMinutes(7), cooldown);
    }

    private async Task SeedAsync(string name, string value)
    {
        await using var db = await _factory.CreateDbContextAsync(
            TestContext.Current.CancellationToken
        );
        db.WaifuGachaRootState.RemoveRange(db.WaifuGachaRootState.Where(r => r.Name == name));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        db.WaifuGachaRootState.Add(new WaifuGachaRootState { Name = name, Value = value });

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
