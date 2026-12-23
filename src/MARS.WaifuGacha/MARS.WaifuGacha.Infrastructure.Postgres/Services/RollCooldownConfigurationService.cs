using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;
using MARS.Shared.Constants.WaifuGacha;

namespace MARS.WaifuGacha.Infrastructure.Postgres.Services;

/// <summary>
/// Кулдауны роллов из общих констант: <c>.constants</c> и переопределений Admin.
/// </summary>
/// <remarks>
/// Значение читается у <see cref="IConstantsProvider"/> на каждый вызов, поэтому
/// изменённое переопределение действует без перезапуска сервиса.
/// </remarks>
public sealed class RollCooldownConfigurationService(IConstantsProvider constants)
{
    private const int DefaultCooldownMinutes = 20;

    /// <summary>Кулдаун ролла указанного типа; при отсутствии/ошибке — 20 минут.</summary>
    public Task<TimeSpan> GetCooldownAsync(
        string rollType,
        CancellationToken cancellationToken = default
    )
    {
        var key = RollCooldownKey(rollType);
        var minutes = ParseMinutes(constants.Get(key)) ?? DefaultCooldownMinutes;

        return Task.FromResult(TimeSpan.FromMinutes(minutes));
    }

    /// <summary>
    /// Ключ кулдауна для типа ролла. Неизвестные типы трактуются как ролл вайфу,
    /// чтобы новая разновидность ролла не ломала существующий дефолт.
    /// </summary>
    private static string RollCooldownKey(string rollType) =>
        CooldownKeysByRollType.GetValueOrDefault(
            rollType?.Trim() ?? string.Empty,
            WaifuGachaConstants.WaifuRollCooldownMinutes
        );

    private static readonly Dictionary<string, string> CooldownKeysByRollType = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        [WaifuGachaConstants.WaifuRollType] = WaifuGachaConstants.WaifuRollCooldownMinutes,
        [WaifuGachaConstants.FumoRollType] = WaifuGachaConstants.FumoRollCooldownMinutes,
        [WaifuGachaConstants.MikuRollType] = WaifuGachaConstants.MikuRollCooldownMinutes,
        [WaifuGachaConstants.FrogRollType] = WaifuGachaConstants.FrogRollCooldownMinutes,
    };

    /// <summary>Ноль и мусор не годятся: нулевой кулдаун превращал бы ролл в спам.</summary>
    private static long? ParseMinutes(string? value) =>
        long.TryParse(value, out var minutes) && minutes > 0 ? minutes : null;
}
