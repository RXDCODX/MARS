namespace MARS.Steam.Application.Services;

/// <summary>Что именно ввёл пользователь в поле «профиль Steam».</summary>
public enum SteamProfileReferenceKind
{
    /// <summary>Готовый SteamID64.</summary>
    SteamId64,

    /// <summary>Ссылка на профиль с числовым идентификатором.</summary>
    ProfileUrl,

    /// <summary>Ссылка на профиль по vanity-имени: его нужно разрешить запросом.</summary>
    VanityUrl,
}
