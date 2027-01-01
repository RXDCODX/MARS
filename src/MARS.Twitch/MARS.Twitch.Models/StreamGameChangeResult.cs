namespace MARS.Twitch.Models;

/// <summary>
/// Итог смены категории трансляции: категория изменена, категория не найдена
/// либо запрос не выполнен.
/// </summary>
public sealed record StreamGameChangeResult(bool Success, string? GameName, bool IsFailure)
{
    public static StreamGameChangeResult Changed(string gameName) => new(true, gameName, false);

    public static StreamGameChangeResult NotFound() => new(false, null, false);

    public static StreamGameChangeResult Failed() => new(false, null, true);
}
