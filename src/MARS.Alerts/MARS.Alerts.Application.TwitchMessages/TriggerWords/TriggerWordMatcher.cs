using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MARS.MediaStorage.Models;
using MARS.Shared.Kernel.Text;

namespace MARS.Alerts.Application.TwitchMessages.TriggerWords;

/// <summary>
/// Подбор алертов по ключевым словам из сообщения чата.
/// </summary>
/// <remarks>
/// Правила перенесены из <c>TwitchMessagesHubAwaker.ClientKeyTriggerAlert</c> один
/// в один, включая две особенности, которые выглядят как опечатки, но являются
/// поведением:
/// <list type="bullet">
/// <item>регуляркой считается всё, что <c>new Regex</c> смог собрать, — то есть
/// и обычное слово; границы слова добавляются автоматически, если триггер не
/// начинается с <c>\b</c>/<c>^</c> и не кончается на <c>\b</c>/<c>$</c>;</item>
/// <item>нескомпилировавшийся токен сравнивается как обычное слово, а фраза с
/// пробелом дополнительно ищется подстрокой.</item>
/// </list>
/// Регулярные выражения собираются с <see cref="RegexOptions.NonBacktracking"/>:
/// текст из чата не должен быть поводом для ReDoS. Токены, которые такой движок
/// не поддерживает (ретроспективные проверки, обратные ссылки), пропускаются —
/// в монолите они роняли весь проход по алертам.
/// </remarks>
public static class TriggerWordMatcher
{
    private const RegexOptions RegexOptions =
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.NonBacktracking;

    /// <summary>
    /// Верхний предел числа записей в кэшах скомпилированных выражений и
    /// разобранных триггеров. Триггеры приходят из БД и могут меняться, поэтому
    /// кэш ограничен: при переполнении очищается целиком (без блокировок и без
    /// роста памяти). Сравнение ключей — по значению строки.
    /// </summary>
    private const int CacheCapacity = 1024;

    private static readonly ConcurrentDictionary<string, string[]?> TokenCache = new(
        StringComparer.Ordinal
    );

    private static readonly ConcurrentDictionary<string, CompiledPattern> RegexCache = new(
        StringComparer.Ordinal
    );

    /// <summary>
    /// Возвращает алерты, у которых хотя бы один триггер совпал с сообщением.
    /// Каждый алерт возвращается один раз: в монолите сработавший дважды алерт
    /// попадал в список дважды и становился вдвое вероятнее в розыгрыше.
    /// </summary>
    /// <param name="alerts">Кандидаты: у каждого проверяется <c>MetaInfo.IsEnabled</c>.</param>
    /// <param name="message">Текст сообщения чата.</param>
    public static IReadOnlyList<MediaInfo> Match(IEnumerable<MediaInfo> alerts, string message)
    {
        var result = new List<MediaInfo>();

        if (string.IsNullOrWhiteSpace(message))
        {
            return result;
        }

        var text = message.Trim();
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        foreach (var alert in alerts)
        {
            var trigger = alert.TextInfo.TriggerWord;

            if (!alert.MetaInfo.IsEnabled || string.IsNullOrWhiteSpace(trigger))
            {
                continue;
            }

            var triggers = GetTokens(trigger);

            if (triggers is null)
            {
                continue;
            }

            var matched = false;

            foreach (var pattern in triggers)
            {
                if (Matches(text, words, pattern))
                {
                    matched = true;
                    break;
                }
            }

            if (matched)
            {
                result.Add(alert);
            }
        }

        return result;
    }

    private static bool Matches(string message, string[] words, string pattern)
    {
        var compiled = GetCompiled(pattern);

        if (compiled.IsValidRegex)
        {
            return MatchesRegex(message, words, compiled);
        }

        return ContainsWord(words, pattern)
            || (
                pattern.Contains(' ')
                && message.Contains(pattern, StringComparison.OrdinalIgnoreCase)
            );
    }

    private static bool MatchesRegex(string message, string[] words, CompiledPattern compiled)
    {
        if (compiled.Regex is null)
        {
            return false;
        }

        if (SafeIsMatch(compiled.Regex, message))
        {
            return true;
        }

        if (compiled.IsAnchored)
        {
            return false;
        }

        foreach (var word in words)
        {
            if (SafeIsMatch(compiled.Regex, word))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsWord(string[] words, string pattern)
    {
        foreach (var word in words)
        {
            if (word.Equals(pattern, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string[]? GetTokens(string trigger)
    {
        if (TokenCache.TryGetValue(trigger, out var cached))
        {
            return cached;
        }

        if (TokenCache.Count >= CacheCapacity)
        {
            TokenCache.Clear();
        }

        return TokenCache.GetOrAdd(trigger, static t => t.SplitWithQuotes());
    }

    private static CompiledPattern GetCompiled(string pattern)
    {
        if (RegexCache.TryGetValue(pattern, out var cached))
        {
            return cached;
        }

        if (RegexCache.Count >= CacheCapacity)
        {
            RegexCache.Clear();
        }

        var compiled = Compile(pattern);
        return RegexCache.GetOrAdd(pattern, compiled);
    }

    private static CompiledPattern Compile(string pattern)
    {
        var isValidRegex = false;

        try
        {
            _ = new Regex(pattern);
            isValidRegex = !string.IsNullOrWhiteSpace(pattern);
        }
        catch (ArgumentException)
        {
            isValidRegex = false;
        }

        if (!isValidRegex)
        {
            return new CompiledPattern(false, string.Empty, false, null);
        }

        var expression = pattern;

        if (
            !expression.StartsWith("\\b", StringComparison.Ordinal)
            && !expression.StartsWith("^", StringComparison.Ordinal)
        )
        {
            expression = "\\b" + expression;
        }

        if (
            !expression.EndsWith("\\b", StringComparison.Ordinal)
            && !expression.EndsWith("$", StringComparison.Ordinal)
        )
        {
            expression += "\\b";
        }

        var isAnchored =
            expression.StartsWith("^", StringComparison.Ordinal)
            || expression.EndsWith("$", StringComparison.Ordinal);

        Regex? regex = null;

        try
        {
            regex = new Regex(expression, RegexOptions);
        }
        catch (ArgumentException)
        {
            regex = null;
        }
        catch (NotSupportedException)
        {
            regex = null;
        }

        return new CompiledPattern(isValidRegex, expression, isAnchored, regex);
    }

    private static bool SafeIsMatch(Regex regex, string input)
    {
        try
        {
            return regex.IsMatch(input);
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    private sealed record CompiledPattern(
        bool IsValidRegex,
        string Expression,
        bool IsAnchored,
        Regex? Regex
    );
}
