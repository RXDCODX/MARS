using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace MARS.Steam.Infrastructure.Steam;

/// <summary>
/// Разбор приглашения в лобби из текста ЛС Steam: XML-подобный тег
/// <c>lobbyinvite</c> или ссылка <c>steam://joinlobby/...</c>.
/// </summary>
internal static partial class SteamLobbyInviteParser
{
    private const int MaxNumericIdLength = 20;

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
            var appIdValue = appIdMatch.Success ? appIdMatch.Groups["value"].Value : null;
            var lobbyIdValue = lobbyIdMatch.Success ? lobbyIdMatch.Groups["value"].Value : null;

            if (
                TryParseAppId(appIdValue, out var parsedAppId)
                && TryParseLobbyId(lobbyIdValue, out var parsedLobbyId)
            )
            {
                appId = parsedAppId;
                lobbyId = parsedLobbyId;
                ownerSteamId64 = TryGetMatchingOwner(message, parsedAppId, parsedLobbyId);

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

        if (!link.Success)
        {
            return false;
        }

        if (
            !TryParseAppId(link.Groups["appid"].Value, out var parsedAppId)
            || !TryParseLobbyId(link.Groups["lobbyid"].Value, out var parsedLobbyId)
        )
        {
            return false;
        }

        appId = parsedAppId;
        lobbyId = parsedLobbyId;
        ownerSteamId64 = link.Groups["owner"].Success ? link.Groups["owner"].Value : null;

        return true;
    }

    /// <summary>
    /// Разбирает lobbyId из <c>connect_string</c> приглашения Steam:
    /// <c>+connect_lobby &lt;digits&gt;</c> с возможными доп. аргументами или
    /// ссылку <c>steam://joinlobby/...</c>.
    /// </summary>
    public static bool TryParseConnectString(string? connectString, out string lobbyId)
    {
        lobbyId = string.Empty;

        if (string.IsNullOrWhiteSpace(connectString))
        {
            return false;
        }

        var match = ConnectLobbyArgument().Match(connectString);

        if (match.Success)
        {
            return TryParseLobbyId(match.Groups["lobbyid"].Value, out lobbyId);
        }

        if (TryParseChatMessage(connectString, out _, out var linkLobbyId, out _))
        {
            lobbyId = linkLobbyId;

            return true;
        }

        return false;
    }

    private static string? TryGetMatchingOwner(string message, int appId, string lobbyId)
    {
        var link = JoinLobbyLink().Match(message);

        if (
            !link.Success
            || !TryParseAppId(link.Groups["appid"].Value, out var linkAppId)
            || !TryParseLobbyId(link.Groups["lobbyid"].Value, out var linkLobbyId)
            || linkAppId != appId
            || !string.Equals(linkLobbyId, lobbyId, StringComparison.Ordinal)
            || !link.Groups["owner"].Success
        )
        {
            return null;
        }

        return link.Groups["owner"].Value;
    }

    private static bool TryParseAppId(string? value, out int appId)
    {
        appId = 0;

        return IsValidDigits(value)
            && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out appId)
            && appId > 0;
    }

    private static bool TryParseLobbyId(string? value, out string lobbyId)
    {
        lobbyId = string.Empty;

        if (!IsValidDigits(value) || !value.Any(character => character != '0'))
        {
            return false;
        }

        lobbyId = value;

        return true;
    }

    private static bool IsValidDigits([NotNullWhen(true)] string? value) =>
        value is { Length: >= 1 and <= MaxNumericIdLength } && value.All(char.IsAsciiDigit);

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

    [GeneratedRegex(
        @"\+connect_lobby\s+(?<lobbyid>\d+)(?=$|\s)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex ConnectLobbyArgument();
}
