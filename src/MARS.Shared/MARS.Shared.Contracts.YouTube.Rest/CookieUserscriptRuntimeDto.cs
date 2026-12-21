namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Активный исполняемый скрипт для загрузчика Tampermonkey.
/// </summary>
public sealed record CookieUserscriptRuntimeDto(
    int Revision,
    string Content,
    DateTimeOffset? UpdatedAtUtc
);
