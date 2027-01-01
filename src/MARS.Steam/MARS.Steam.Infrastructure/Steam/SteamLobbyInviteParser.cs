using System.Globalization;
using System.Text.RegularExpressions;

namespace MARS.Steam.Infrastructure.Steam;

/// <summary>
/// Разбор приглашения в лобби из текста ЛС Steam: XML-подобный тег
/// <c>lobbyinvite</c> или ссылка <c>steam://joinlobby/...</c>.
/// </summary>
internal static partial class SteamLobbyInviteParser
{
    public static bool TryParseInviteGame(
        string? message,
        out int appId,
        out string lobbyId,
        out string? ownerSteamId64
    )
    {
        Reset(out appId, out lobbyId, out ownerSteamId64);

        if (string.IsNullOrWhiteSpace(message))
        {
            return false;
        }

        var tag = LobbyInviteTag().Match(message);

        if (tag.Success)
        {
            var attributes = tag.Groups["attrs"].Value;
            var appIdMatch = AppIdAttribute().Match(attributes);
            var lobbyIdMatch = LobbyIdAttribute().Match(attributes);

            if (
                appIdMatch.Success
                && lobbyIdMatch.Success
                && int.TryParse(
                    appIdMatch.Groups["value"].Value,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsedAppId
                )
                && parsedAppId > 0
            )
            {
                appId = parsedAppId;
                lobbyId = lobbyIdMatch.Groups["value"].Value;

                var link = JoinLobbyLink().Match(message);
                ownerSteamId64 =
                    link.Success && link.Groups["owner"].Success
                        ? link.Groups["owner"].Value
                        : null;

                return true;
            }
        }

        return TryParseChatMessage(message, out appId, out lobbyId, out ownerSteamId64);
    }

    public static bool TryParseChatMessage(
        string? message,
        out int appId,
        out string lobbyId,
        out string? ownerSteamId64
    )
    {
        Reset(out appId, out lobbyId, out ownerSteamId64);

        if (string.IsNullOrWhiteSpace(message))
        {
            return false;
        }

        var link = JoinLobbyLink().Match(message);

        if (
            !link.Success
            || !int.TryParse(
                link.Groups["appid"].Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsedAppId
            )
            || parsedAppId <= 0
        )
        {
            return false;
        }

        appId = parsedAppId;
        lobbyId = link.Groups["lobbyid"].Value;
        ownerSteamId64 = link.Groups["owner"].Success ? link.Groups["owner"].Value : null;

        return true;
    }

    private static void Reset(out int appId, out string lobbyId, out string? ownerSteamId64)
    {
        appId = 0;
        lobbyId = string.Empty;
        ownerSteamId64 = null;
    }

    [GeneratedRegex(
        @"\[\s*lobbyinvite\b(?<attrs>[^\]]*)\]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex LobbyInviteTag();

    [GeneratedRegex(
        @"\bappid\s*=\s*[""']?(?<value>\d+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex AppIdAttribute();

    [GeneratedRegex(
        @"\blobbyid\s*=\s*[""']?(?<value>\d+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex LobbyIdAttribute();

    [GeneratedRegex(
        @"steam://joinlobby/(?<appid>\d+)/(?<lobbyid>\d+)(?:/(?<owner>\d+))?(?![\w/])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex JoinLobbyLink();
}
