using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Constants.WaifuGacha;
using MARS.WaifuGacha.Infrastructure.Postgres.Services;

namespace MARS.WaifuGacha.Tests.Services;

/// <summary>
/// Кулдауны роллов из общих констант.
///
/// Значение читается у провайдера на каждый вызов, поэтому тест меняет
/// значение без пересоздания сервиса: переопределение Admin должно действовать
/// без перезапуска.
/// </summary>
public class RollCooldownConfigurationServiceTests
{
    private readonly FakeConstantsProvider _constants = new();
    private readonly RollCooldownConfigurationService _service;

    public RollCooldownConfigurationServiceTests() => _service = new(_constants);

    [Fact]
    public async Task MissingConfigurationFallsBackToTwentyMinutes()
    {
        var cooldown = await _service.GetCooldownAsync(
            WaifuGachaConstants.WaifuRollType,
            TestContext.Current.CancellationToken
        );

        Assert.Equal(TimeSpan.FromMinutes(20), cooldown);
    }

    [Fact]
    public async Task ConfiguredValueIsRead()
    {
        _constants.Set(WaifuGachaConstants.FumoRollCooldownMinutes, "45");

        var cooldown = await _service.GetCooldownAsync(
            WaifuGachaConstants.FumoRollType,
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
        _constants.Set(WaifuGachaConstants.MikuRollCooldownMinutes, value);

        var cooldown = await _service.GetCooldownAsync(
            WaifuGachaConstants.MikuRollType,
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
        _constants.Set(WaifuGachaConstants.WaifuRollCooldownMinutes, "7");

        var cooldown = await _service.GetCooldownAsync(
            "что-то новое",
            TestContext.Current.CancellationToken
        );

        Assert.Equal(TimeSpan.FromMinutes(7), cooldown);
    }

    /// <summary>
    /// Сервис не кэширует значение: смена константы на лету видна следующему
    /// вызову, иначе переопределение из Admin требовало бы перезапуска.
    /// </summary>
    [Fact]
    public async Task ChangedValueIsVisibleWithoutRestart()
    {
        var token = TestContext.Current.CancellationToken;
        var before = await _service.GetCooldownAsync(WaifuGachaConstants.WaifuRollType, token);

        _constants.Set(WaifuGachaConstants.WaifuRollCooldownMinutes, "7");

        var after = await _service.GetCooldownAsync(WaifuGachaConstants.WaifuRollType, token);

        Assert.Equal(TimeSpan.FromMinutes(20), before);
        Assert.Equal(TimeSpan.FromMinutes(7), after);
    }

    private sealed class FakeConstantsProvider : IConstantsProvider
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, string> Values => _values;

        public event Action? Changed;

        public string? Get(string key) => _values.GetValueOrDefault(key);

        public void Set(string key, string value)
        {
            _values[key] = value;
            Changed?.Invoke();
        }
    }
}
