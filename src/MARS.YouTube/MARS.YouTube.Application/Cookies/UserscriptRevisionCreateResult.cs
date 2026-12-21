namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Результат создания ревизии: новая строка и удалённые при прунинге ревизии.
/// </summary>
public sealed record UserscriptRevisionCreateResult(
    UserscriptRevision Created,
    IReadOnlyList<UserscriptRevision> Pruned
);
