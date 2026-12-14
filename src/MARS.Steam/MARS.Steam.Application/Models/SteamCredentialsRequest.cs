namespace MARS.Steam.Application.Models;

/// <summary>Вход по логину и паролю (плюс код Steam Guard, если сервис его потребует).</summary>
public sealed record SteamCredentialsRequest(string Login, string Password, string? GuardCode);
