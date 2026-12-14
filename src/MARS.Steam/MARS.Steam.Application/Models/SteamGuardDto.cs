namespace MARS.Steam.Application.Models;

/// <summary>Требуемый ввод кода Steam Guard при входе по логину и паролю.</summary>
public sealed record SteamGuardDto(string CodeType, string? EmailDomain);
