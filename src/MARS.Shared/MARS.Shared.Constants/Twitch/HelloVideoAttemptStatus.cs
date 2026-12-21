using MARS.Shared.Constants.Twitch;

namespace MARS.Shared.Constants.Twitch;

public static class HelloVideoAttemptStatus
{
    /// <summary>Алерт отправлен, подтверждение ещё не пришло.</summary>
    public const string Pending = "pending";

    /// <summary>Оверлей подтвердил полный показ.</summary>
    public const string Played = "played";

    /// <summary>Показ не подтверждён: ошибка плеера, таймаут или нет оверлея.</summary>
    public const string Failed = "failed";
}
