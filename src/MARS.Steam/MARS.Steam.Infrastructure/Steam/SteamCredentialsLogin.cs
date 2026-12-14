namespace MARS.Steam.Infrastructure.Steam;

/// <summary>
/// Начатая сессия входа по логину и паролю.
/// </summary>
/// <remarks>
/// Ожидание исхода вынесено в делегат: SteamKit2 держит его в фоновой задаче,
/// а тест подставляет управляемую.
/// </remarks>
public sealed class SteamCredentialsLogin(
    string? steamId64,
    Func<CancellationToken, Task<SteamAuthTokens>> waitForResult
)
{
    /// <summary>SteamID64 аккаунта, если Steam сообщил его при начале входа.</summary>
    public string? SteamId64 { get; } = steamId64;

    public Task<SteamAuthTokens> WaitForResultAsync(CancellationToken cancellationToken) =>
        waitForResult(cancellationToken);
}
