namespace MARS.Steam.Infrastructure.Steam;

/// <summary>
/// Начатая QR-сессия входа: ссылка на код и шаг опроса.
/// </summary>
/// <remarks>
/// Обёртка нужна, чтобы <see cref="SteamLoginSession" /> не зависел от
/// SteamKit2-типа сессии напрямую и проверялся тестами без сети.
/// </remarks>
public sealed class SteamQrLogin(string challengeUrl, Func<Task<SteamAuthTokens?>> poll)
{
    public string ChallengeUrl { get; } = challengeUrl;

    /// <summary>Один шаг опроса; <c>null</c> — пользователь ещё не подтвердил вход.</summary>
    public Task<SteamAuthTokens?> PollAsync() => poll();
}
