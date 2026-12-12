namespace MARS.Twitch.Infrastructure.Services.HelloVideos;

/// <summary>
/// Значения колонки <c>LastAttemptStatus</c>. Строки, а не enum: колонка
/// читается админкой напрямую и не должна зависеть от нумерации C#.
/// </summary>
public static class HelloVideoAttemptStatus
{
    /// <summary>Алерт отправлен, подтверждение ещё не пришло.</summary>
    public const string Pending = "pending";

    /// <summary>Оверлей подтвердил полный показ.</summary>
    public const string Played = "played";

    /// <summary>Показ не подтверждён: ошибка плеера, таймаут или нет оверлея.</summary>
    public const string Failed = "failed";
}
