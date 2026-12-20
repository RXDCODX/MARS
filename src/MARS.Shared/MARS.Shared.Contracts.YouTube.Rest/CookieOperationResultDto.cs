namespace MARS.Shared.Contracts.YouTube.Rest;

/// <summary>
/// Результат загрузки, удаления или перепроверки cookies.
/// </summary>
public sealed record CookieOperationResultDto(
    bool Succeeded,
    string Outcome,
    string Message,
    CookieManagementStatusDto Status
);
