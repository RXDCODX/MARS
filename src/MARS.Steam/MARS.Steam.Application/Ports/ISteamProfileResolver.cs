namespace MARS.Steam.Application.Ports;

/// <summary>
/// Приводит ссылку или идентификатор к SteamID64 без Steam Web API key.
/// </summary>
public interface ISteamProfileResolver
{
    /// <summary>SteamID64 либо <c>null</c>, если вход не является профилем Steam.</summary>
    Task<string?> ResolveAsync(string input, CancellationToken cancellationToken = default);
}
