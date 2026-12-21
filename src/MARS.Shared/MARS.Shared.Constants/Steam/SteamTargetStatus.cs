using MARS.Shared.Constants.Steam;

namespace MARS.Shared.Constants.Steam;

public static class SteamTargetStatus
{
    public const string InLobby = "в лобби";

    public const string NotInLobby = "не в лобби";

    /// <summary>
    /// Цель не в друзьях бот-аккаунта: Steam не присылает presence для
    /// не-друзей, и «не в лобби» здесь было бы неправдой.
    /// </summary>
    public const string NotFriend = "не в друзьях";

    /// <summary>Сессия Steam не залогинена или оборвана: знать что-либо о цели нельзя.</summary>
    public const string AccountOffline = "steam офлайн";
}
