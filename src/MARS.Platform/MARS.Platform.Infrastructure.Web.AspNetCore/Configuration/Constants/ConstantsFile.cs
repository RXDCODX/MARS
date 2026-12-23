using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;

/// <summary>
/// Разбор <c>.constants</c> теми же правилами, что и MSBuild-валидатор из
/// <c>Directory.Build.targets</c>: строки <c>KEY=VALUE</c>, комментарии и пустые
/// строки пропускаются, ключ не дублируется, значение не пустое и не заглушка.
/// </summary>
/// <remarks>
/// Ошибки не бросаются: файл читается и на старте, и на каждом обновлении, а
/// испорченная строка не должна уносить остальные значения. Две обязательные
/// строки комментария перед ключом проверяет сборка, здесь они просто
/// игнорируются. Тексты ошибок содержат только номер строки и ключ: значения
/// не логируются.
/// </remarks>
public static class ConstantsFile
{
    private static readonly Regex KeyPattern = new(
        "^[A-Za-z_][A-Za-z0-9_]*=",
        RegexOptions.CultureInvariant
    );

    private static readonly Regex PlaceholderPattern = new(
        "^\\s*(<.*>|TODO|CHANGE_ME|REPLACE_ME)\\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    );

    /// <summary>Значения в порядке файла и ошибки разбора.</summary>
    public sealed record Content(
        IReadOnlyList<KeyValuePair<string, string>> Values,
        IReadOnlyList<string> Errors
    );

    public static Content Read(string path) => Parse(File.ReadAllLines(path));

    public static Content Parse(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var values = new List<KeyValuePair<string, string>>();
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var errors = new List<string>();
        var lineNumber = 0;

        foreach (var line in lines)
        {
            lineNumber++;
            var trimmed = line.Trim();

            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            if (!KeyPattern.IsMatch(trimmed))
            {
                errors.Add($"{lineNumber}: строка не похожа на KEY=VALUE.");
                continue;
            }

            var separator = trimmed.IndexOf('=');
            var key = trimmed[..separator];
            var value = trimmed[(separator + 1)..].Trim();

            if (seen.TryGetValue(key, out var firstLine))
            {
                errors.Add($"{lineNumber}: ключ {key} уже объявлен в строке {firstLine}.");
                continue;
            }

            seen[key] = lineNumber;

            if (value.Length == 0)
            {
                errors.Add($"{lineNumber}: у ключа {key} пустое значение.");
                continue;
            }

            if (PlaceholderPattern.IsMatch(value))
            {
                errors.Add($"{lineNumber}: у ключа {key} значение-заглушка.");
                continue;
            }

            values.Add(new KeyValuePair<string, string>(key, value));
        }

        return new Content(values, errors);
    }
}
