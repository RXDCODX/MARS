namespace MARS.Steam.Application.Models;

/// <summary>
/// Исход шага входа. <see cref="Status"/>: <c>pending</c>, <c>guard-required</c>,
/// <c>succeeded</c>, <c>failed</c>.
/// </summary>
public sealed record SteamLoginStatusDto(
    string Status,
    string? SteamId64,
    string? AccountName,
    string? Message
)
{
    public static SteamLoginStatusDto Pending { get; } = new("pending", null, null, null);

    public static SteamLoginStatusDto Failed(string message) => new("failed", null, null, message);

    public static SteamLoginStatusDto Succeeded(string? steamId64, string? accountName) =>
        new("succeeded", steamId64, accountName, null);

    public static SteamLoginStatusDto GuardRequired(string codeType, string? emailDomain) =>
        new("guard-required", null, null, $"{codeType}|{emailDomain}");
}
