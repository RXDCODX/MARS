namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Состояние одной запомненной canary-цели.
/// </summary>
public sealed record CookieProbeTargetHealthDto(
    string Label,
    string? SafeUrl,
    int FailureCount,
    DateTimeOffset FirstFailedAtUtc,
    DateTimeOffset LastFailedAtUtc,
    DateTimeOffset? LastCheckedAtUtc,
    string? LastOutcome,
    string? LastError
);
