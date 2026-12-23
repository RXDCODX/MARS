namespace MARS.SoundRequest.Application.Configuration;

/// <summary>
/// Реквизиты приложения Spotify Web API (Client Credentials).
/// Без <see cref="ClientId"/> и <see cref="ClientSecret"/> заказ Spotify отключён.
/// </summary>
public sealed class SpotifyConfiguration
{
    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>
    /// Адрес API метаданных. Переопределяется в тестах на локальную заглушку.
    /// </summary>
    public string ApiBaseUrl { get; set; } = "https://api.spotify.com";

    /// <summary>
    /// Адрес выдачи токена. Переопределяется в тестах на локальную заглушку.
    /// </summary>
    public string AccountsBaseUrl { get; set; } = "https://accounts.spotify.com";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);

    public string EffectiveApiBaseUrl => TrimTrailingSlash(ApiBaseUrl, "https://api.spotify.com");

    public string EffectiveAccountsBaseUrl =>
        TrimTrailingSlash(AccountsBaseUrl, "https://accounts.spotify.com");

    private static string TrimTrailingSlash(string value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.TrimEnd('/');
}
