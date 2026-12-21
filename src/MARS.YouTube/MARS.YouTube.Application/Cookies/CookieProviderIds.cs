namespace MARS.YouTube.Application.Cookies;

/// <summary>
/// Стабильные slug-имена провайдеров в API и БД.
/// </summary>
public static class CookieProviderIds
{
    private const string YouTube = "youtube";
    private const string YandexMusic = "yandex-music";

    public static IReadOnlyList<string> All { get; } = [YouTube, YandexMusic];

    public static string ToSlug(CookieProvider provider) =>
        provider switch
        {
            CookieProvider.YouTube => YouTube,
            CookieProvider.YandexMusic => YandexMusic,
            _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
        };

    public static string ToDisplayName(CookieProvider provider) =>
        provider switch
        {
            CookieProvider.YouTube => "YouTube",
            CookieProvider.YandexMusic => "Яндекс.Музыка",
            _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
        };

    public static bool TryParse(string? value, out CookieProvider provider)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case YouTube:
                provider = CookieProvider.YouTube;
                return true;
            case YandexMusic:
                provider = CookieProvider.YandexMusic;
                return true;
            default:
                provider = default;
                return false;
        }
    }

    public static bool TryParseSlug(string? value, out CookieProvider provider) =>
        TryParse(value, out provider);
}
