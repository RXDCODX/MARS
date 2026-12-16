namespace MARS.Commands.Application.Services.TekkenFrameData;

/// <summary>
/// Нормализация ввода и замены обозначений команд, портированные из старого
/// монолита. Алиасы персонажей и стойки живут в БД/метаданных источника.
/// </summary>
internal static class TekkenAliases
{
    private static readonly KeyValuePair<string, string>[] MoveInputReplacer =
    [
        new("cd+", "fnddf"),
        new("cd", "fnddf"),
        new("wr+", "fff"),
        new("wr", "fff"),
        new("hcb", "fdfddbb"),
        new("hcf", "bdbddff"),
        new("dp+", "fddf"),
        new("dp", "fddf"),
        new(" ", ""),
        new(",", ""),
        new("/", ""),
        new("d+", "d"),
        new("f+", "f"),
        new("u+", "u"),
        new("b+", "b"),
        new("n+", "n"),
        new("ws+", "ws"),
        new("fc+", "fc"),
        new("ra+", "ra"),
        new("rd+", "rd"),
        new("ss+", "ss"),
        new("(", ""),
        new(")", ""),
        new("*+", "*"),
        new("hold", "*"),
    ];

    public static string NormalizeName(string value) =>
        value.Trim().ToLowerInvariant().Replace('-', ' ');

    public static string ReplaceCommandCharacters(string command)
    {
        var result = command.ToLowerInvariant();

        foreach (var pair in MoveInputReplacer)
        {
            result = result.Replace(pair.Key, pair.Value, StringComparison.Ordinal);
        }

        return result;
    }
}
