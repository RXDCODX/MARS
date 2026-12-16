using MARS.Tekken.Domain.Entities;

namespace MARS.Tekken.Application.Ports;

public interface ITekkenRepository
{
    Task<TrackerSettings> GetSettingsAsync(CancellationToken cancellationToken = default);

    Task SaveSettingsAsync(TrackerSettings settings, CancellationToken cancellationToken = default);

    Task<TrackedTarget?> GetTargetAsync(CancellationToken cancellationToken = default);

    Task SaveTargetAsync(TrackedTarget target, CancellationToken cancellationToken = default);

    Task<TekkenConnectionState?> GetConnectionAsync(CancellationToken cancellationToken = default);

    Task SaveConnectionAsync(
        TekkenConnectionState connection,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlySet<string>> GetKnownBattleIdsAsync(
        string polarisId,
        CancellationToken cancellationToken = default
    );

    Task SavePollResultAsync(
        TrackedTarget target,
        IReadOnlyCollection<RankedBattle> newBattles,
        RankPointChange? pointChange,
        CancellationToken cancellationToken = default
    );

    Task ClearTargetAndDataAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RankedBattle>> GetBattlesSinceAsync(
        string polarisId,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<RankPointChange>> GetPointChangesSinceAsync(
        string polarisId,
        DateTimeOffset sinceUtc,
        CancellationToken cancellationToken = default
    );
}
