namespace MARS.SoundRequest.Application.Configuration;

/// <summary>
/// Реквизиты приложения Spotify Web API (Client Credentials).
/// Без <see cref="ClientId"/> и <see cref="ClientSecret"/> заказ Spotify отключён.
/// </summary>
public sealed class SpotifyConfiguration
{
    private const string DefaultApiBaseUrl = "https://api.spotify.com";
    private const string DefaultAccountsBaseUrl = "https://accounts.spotify.com";

    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>
    /// Адрес API метаданных. Переопределяется в тестах на локальную заглушку.
    /// </summary>
    public string ApiBaseUrl { get; set; } = DefaultApiBaseUrl;

    /// <summary>
    /// Адрес выдачи токена. Переопределяется в тестах на локальную заглушку.
    /// </summary>
    public string AccountsBaseUrl { get; set; } = DefaultAccountsBaseUrl;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);

    public string EffectiveApiBaseUrl => TrimTrailingSlash(ApiBaseUrl, DefaultApiBaseUrl);

    public string EffectiveAccountsBaseUrl =>
        TrimTrailingSlash(AccountsBaseUrl, DefaultAccountsBaseUrl);

    private static string TrimTrailingSlash(string value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.TrimEnd('/');
}
