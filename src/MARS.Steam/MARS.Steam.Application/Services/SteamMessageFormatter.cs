using System.Text.RegularExpressions;
using static MARS.Shared.Constants.Steam.SteamMessageFormatterConstants;

namespace MARS.Steam.Application.Services;

/// <summary>
/// Текст сообщения из шаблона. Плейсхолдеры: <c>{game}</c>, <c>{appid}</c>,
/// <c>{lobbyId}</c>, <c>{link}</c>, <c>{role}</c>, <c>{members}</c>, <c>{max}</c>,
/// <c>{status}</c>.
/// </summary>
public static partial class SteamMessageFormatter
{
    public static string Format(string? template, SteamMessageContext context)
    {
        var text = string.IsNullOrWhiteSpace(template) ? DefaultLobbyTemplate : template;

        return Placeholder()
            .Replace(
                text,
                match =>
                    match.Groups["name"].Value switch
                    {
                        "game" => context.Game,
                        "appid" => context.AppId,
                        "lobbyId" => context.LobbyId,
                        "link" => context.Link,
                        "role" => context.Role,
                        "members" => context.Members,
                        "max" => context.Max,
                        "status" => context.Status,
                        // Неизвестный плейсхолдер — пустая строка, а не исключение:
                        // опечатка в шаблоне не должна глушить уведомления.
                        _ => string.Empty,
                    }
            );
    }

    [GeneratedRegex(@"\{(?<name>\w+)\}")]
    private static partial Regex Placeholder();
}
