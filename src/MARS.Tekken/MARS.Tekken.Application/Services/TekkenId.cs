using System.Text.RegularExpressions;

namespace MARS.Tekken.Application.Services;

/// <summary>Нормализация и проверка Tekken ID (polarisId без дефисов).</summary>
public static partial class TekkenId
{
    public static string Normalize(string? input) =>
        (input ?? string.Empty).Replace("-", string.Empty).Replace(" ", string.Empty).Trim();

    public static bool IsValid(string normalized) =>
        normalized.Length == 12 && normalized.All(char.IsLetterOrDigit);

    public static string Format(string normalized) =>
        normalized.Length == 12
            ? $"{normalized[..4]}-{normalized[4..8]}-{normalized[8..]}"
            : normalized;

    [GeneratedRegex("^[A-Za-z0-9]{12}$")]
    public static partial Regex Pattern();
}
