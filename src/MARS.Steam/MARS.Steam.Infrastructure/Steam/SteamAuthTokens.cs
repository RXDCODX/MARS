namespace MARS.Steam.Infrastructure.Steam;

/// <summary>Итог успешного входа Steam: имя аккаунта и refresh token.</summary>
public sealed record SteamAuthTokens(string? AccountName, string RefreshToken);
