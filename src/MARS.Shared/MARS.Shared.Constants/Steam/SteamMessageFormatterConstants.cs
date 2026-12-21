using MARS.Shared.Constants.Steam;

namespace MARS.Shared.Constants.Steam;

public static class SteamMessageFormatterConstants
{
    /// <summary>Текст по умолчанию, когда цель не задала свой шаблон.</summary>
    public const string DefaultLobbyTemplate = "🎮 {game}: лобби открыто — {link}";

    /// <summary>Текст сообщения «лобби закрыто».</summary>
    public const string DefaultLobbyClosedTemplate = "🎮 {game}: лобби закрыто";
}
