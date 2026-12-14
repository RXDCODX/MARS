using System.Text.RegularExpressions;

namespace MARS.Steam.Application.Services;

/// <summary>Значения плейсхолдеров сообщения о лобби.</summary>
/// <remarks>
/// Все поля — строки: отсутствующее значение подставляется пустой строкой, и
/// шаблон не должен падать из-за того, что поле не удалось узнать.
/// </remarks>
public sealed record SteamMessageContext(
    string Game,
    string AppId,
    string LobbyId,
    string Link,
    string Role,
    string Members,
    string Max,
    string Status
);

/// <summary>
/// Текст сообщения из шаблона. Плейсхолдеры: <c>{game}</c>, <c>{appid}</c>,
/// <c>{lobbyId}</c>, <c>{link}</c>, <c>{role}</c>, <c>{members}</c>, <c>{max}</c>,
/// <c>{status}</c>.
/// </summary>
public static partial class SteamMessageFormatter
{
    /// <summary>Текст по умолчанию, когда цель не задала свой шаблон.</summary>
    public const string DefaultLobbyTemplate = "🎮 {game}: лобби открыто — {link}";

    /// <summary>Текст сообщения «лобби закрыто».</summary>
    public const string DefaultLobbyClosedTemplate = "🎮 {game}: лобби закрыто";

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
