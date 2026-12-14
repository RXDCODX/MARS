using System.Text.RegularExpressions;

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

/// <summary>Разобранная ссылка на профиль.</summary>
public sealed record SteamProfileReference(SteamProfileReferenceKind Kind, string Value);

/// <summary>
/// Разбор SteamID64 и ссылок на профиль без Steam Web API key.
/// </summary>
/// <remarks>
/// Поддерживаются <c>steamcommunity.com/profiles/&lt;id&gt;</c>,
/// <c>steamcommunity.com/id/&lt;vanity&gt;</c>, <c>steamdb.info/profiles/&lt;id&gt;</c>
/// и голый SteamID64. Только разбор: сеть — дело
/// <c>ISteamProfileResolver</c>, поэтому все случаи проверяются юнит-тестами.
/// </remarks>
public static partial class SteamProfileReferenceParser
{
    private static readonly string[] KnownHosts = ["steamcommunity.com", "steamdb.info"];

    public static bool TryParse(string? input, out SteamProfileReference reference)
    {
        reference = new SteamProfileReference(SteamProfileReferenceKind.SteamId64, string.Empty);

        var value = input?.Trim();

        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        if (value.Contains("://", StringComparison.Ordinal))
        {
            value = value[(value.IndexOf("://", StringComparison.Ordinal) + 3)..];
        }

        value = value.TrimEnd('/');

        // Хост отбрасывается только известный: иначе чужая ссылка с похожим
        // путём молча превратилась бы в чужой SteamID64.
        var slash = value.IndexOf('/', StringComparison.Ordinal);

        if (slash > 0)
        {
            var host = value[..slash];

            if (host.Contains('.', StringComparison.Ordinal))
            {
                if (!IsKnownHost(host))
                {
                    return false;
                }

                value = value[(slash + 1)..];
            }
        }

        var profile = ProfilePath().Match(value);
        if (profile.Success)
        {
            return TryParseSteamId(profile.Groups["id"].Value, out reference);
        }

        var vanity = VanityPath().Match(value);
        if (vanity.Success)
        {
            reference = new SteamProfileReference(
                SteamProfileReferenceKind.VanityUrl,
                vanity.Groups["vanity"].Value
            );

            return true;
        }

        return TryParseSteamId(value, out reference);
    }

    private static bool IsKnownHost(string host) =>
        KnownHosts.Any(known =>
            host.Equals(known, StringComparison.OrdinalIgnoreCase)
            || host.EndsWith("." + known, StringComparison.OrdinalIgnoreCase)
        );

    private static bool TryParseSteamId(string value, out SteamProfileReference reference)
    {
        reference = new SteamProfileReference(SteamProfileReferenceKind.SteamId64, string.Empty);

        if (!SteamId64().IsMatch(value) || !ulong.TryParse(value, out _))
        {
            return false;
        }

        reference = new SteamProfileReference(SteamProfileReferenceKind.SteamId64, value);

        return true;
    }

    /// <summary>
    /// 17 цифр: SteamID64 начинается с 7656119… и всегда 17 знаков. Более
    /// короткое число — это account id, а не профиль, и принимать его молча
    /// значило бы сохранить цель, которая никогда не совпадёт.
    /// </summary>
    [GeneratedRegex(@"^\d{17}$")]
    private static partial Regex SteamId64();

    [GeneratedRegex(@"(?:^|/)profiles/(?<id>\d{17})(?:$|/)", RegexOptions.IgnoreCase)]
    private static partial Regex ProfilePath();

    [GeneratedRegex(@"(?:^|/)id/(?<vanity>[A-Za-z0-9_\-\.]+)(?:$|/)", RegexOptions.IgnoreCase)]
    private static partial Regex VanityPath();
}
