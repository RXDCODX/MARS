using MARS.Shared.Constants.Scoreboard;

namespace MARS.Shared.Constants.Scoreboard;

public static class ScoreboardHubRelayConstants
{
    /// <summary>
    /// Имя подписки реле. На поведение не влияет: имя нужно только для
    /// исключения отправителя из рассылки.
    /// </summary>
    public const string SubscriberId = "scoreboard";

    /// <summary>
    /// Ёмкость очереди реле. Стандартных 64 хватает: события табло идут на
    /// каждое изменение счёта, и всплеска сотен записей не бывает.
    /// </summary>
    public const int SubscriptionCapacity = 128;
}
