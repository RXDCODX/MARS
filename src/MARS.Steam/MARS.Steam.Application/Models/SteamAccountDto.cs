namespace MARS.Steam.Application.Models;

/// <summary>Учётная запись для UI. Refresh token наружу не отдаётся.</summary>
public sealed record SteamAccountDto(
    int Id,
    string? SteamId64,
    string? AccountName,
    DateTime CreatedAtUtc,
    DateTime? LastLogonAtUtc,
    string? LastError,
    bool HasRefreshToken
);
