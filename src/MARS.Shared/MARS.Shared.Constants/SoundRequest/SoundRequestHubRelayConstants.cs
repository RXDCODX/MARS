using MARS.Shared.Constants.SoundRequest;

namespace MARS.Shared.Constants.SoundRequest;

public static class SoundRequestHubRelayConstants
{
    /// <summary>
    /// Имя подписки реле. На поведение не влияет: имя нужно только для
    /// исключения отправителя из рассылки.
    /// </summary>
    public const string SubscriberId = "sound-request";

    /// <summary>
    /// Ёмкость очереди реле. Стандартных 64 хватает: события приходят на
    /// каждое изменение очереди, и всплеска из сотен записей не бывает —
    /// очередь на приёмной стороне мала.
    /// </summary>
    public const int SubscriptionCapacity = 128;
}
