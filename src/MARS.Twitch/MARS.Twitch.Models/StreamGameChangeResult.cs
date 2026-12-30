namespace MARS.Twitch.Models;

/// <summary>
/// Итог смены категории трансляции: категория изменена, точного совпадения нет
/// и есть похожие варианты, либо запрос не выполнен.
/// </summary>
public sealed record StreamGameChangeResult(
    bool Success,
    string? GameName,
    IReadOnlyList<string> Candidates,
    bool IsFailure
)
{
    public static StreamGameChangeResult Changed(string gameName) => new(true, gameName, [], false);

    public static StreamGameChangeResult NotFound() => new(false, null, [], false);

    public static StreamGameChangeResult WithCandidates(IReadOnlyList<string> candidates) =>
        new(false, null, candidates, false);

    public static StreamGameChangeResult Failed() => new(false, null, [], true);
}
