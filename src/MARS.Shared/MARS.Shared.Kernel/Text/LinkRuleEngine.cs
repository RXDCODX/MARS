using System.Text;
using System.Text.RegularExpressions;

namespace MARS.Shared.Kernel.Text;

/// <summary>
/// Общий детерминированный движок правил замены ссылок для Telegram и Discord.
/// </summary>
/// <remarks>
/// Движок ничего не знает о платформах, кроме маски <see cref="LinkRulePlatform"/>,
/// и ничего не логирует: пропуск правила — это штатный результат, а не событие.
/// Правила применяются по порядку к накопленному тексту, поэтому цепочка
/// <c>twitter.com → x.com → fixupx.com</c> даёт одно итоговое значение, а не два.
/// </remarks>
public static class LinkRuleEngine
{
    /// <summary>
    /// Предел выполнения одного регулярного выражения. Пользовательский шаблон
    /// может быть катастрофическим по бэктрекингу, и без таймаута одно сообщение
    /// вешало бы обработчик чата.
    /// </summary>
    public static TimeSpan DefaultRegexTimeout { get; } = TimeSpan.FromMilliseconds(200);

    /// <summary>
    /// Применяет правила к тексту сообщения. Возвращает по одной записи на
    /// сработавшее правило в порядке применения.
    /// </summary>
    public static IReadOnlyList<LinkRuleMatch> Evaluate(
        string? text,
        IReadOnlyList<LinkRuleDefinition> rules,
        LinkRulePlatform platform,
        LinkRuleContext context
    )
    {
        var result = new List<LinkRuleMatch>();

        if (string.IsNullOrEmpty(text) || rules is null || rules.Count == 0 || context is null)
        {
            return result;
        }

        var variables = context.Variables;
        var applied = new List<AppliedRule>();

        var working = text;
        foreach (var rule in SelectRules(rules, platform, context))
        {
            var regex = TryCreateRegex(rule.Pattern);
            if (regex is null)
            {
                continue;
            }

            var values = new List<(string Original, string Replaced)>();
            if (!TryReplace(rule, regex, working, variables, values, out var updated))
            {
                continue;
            }

            working = updated;
            applied.Add(new AppliedRule(rule, regex, values));
        }

        for (var index = 0; index < applied.Count; index++)
        {
            var current = applied[index];
            var links = new List<string>();

            foreach (var (original, replaced) in current.Values)
            {
                if (string.Equals(original, replaced, StringComparison.Ordinal))
                {
                    continue;
                }

                if (IsChangedLater(replaced, index, applied, variables))
                {
                    continue;
                }

                if (!links.Contains(replaced, StringComparer.Ordinal))
                {
                    links.Add(replaced);
                }
            }

            if (links.Count > 0)
            {
                result.Add(
                    new LinkRuleMatch(
                        current.Definition.Id,
                        current.Definition.Order,
                        current.Definition.Action,
                        links
                    )
                );
            }
        }

        return result;
    }

    /// <summary>
    /// Проверка шаблона до сохранения правила. <c>null</c> — шаблон валиден.
    /// </summary>
    public static string? ValidatePattern(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return "Шаблон не может быть пустым.";
        }

        try
        {
            _ = new Regex(pattern, RegexOptions.CultureInvariant, DefaultRegexTimeout);
            return null;
        }
        catch (ArgumentException)
        {
            return "Некорректное регулярное выражение.";
        }
    }

    /// <summary>
    /// Проверка синтаксиса шаблона замены: незакрытая <c>{</c> и пустое <c>{}</c>.
    /// <c>null</c> — шаблон валиден.
    /// </summary>
    /// <remarks>
    /// Принадлежность имени переменной каталогу платформы здесь не проверяется:
    /// у Telegram и Discord разные наборы, и место правил (MARS.Settings) о них
    /// знать не может.
    /// </remarks>
    public static string? ValidateReplacement(string? replacement)
    {
        if (string.IsNullOrWhiteSpace(replacement))
        {
            return "Текст замены не может быть пустым.";
        }

        for (var index = 0; index < replacement.Length; index++)
        {
            if (replacement[index] != '{')
            {
                continue;
            }

            if (index + 1 < replacement.Length && replacement[index + 1] == '{')
            {
                index++;
                continue;
            }

            var end = replacement.IndexOf('}', index + 1);

            if (end < 0)
            {
                return "В тексте замены есть { без парной }.";
            }

            if (end == index + 1)
            {
                return "В тексте замены пустое имя переменной: {}.";
            }

            index = end;
        }

        return null;
    }

    /// <summary>
    /// Переменные шаблона замены, которых нет среди известных. Нужна панели,
    /// чтобы не сохранить правило, которое молча никогда не сработает.
    /// </summary>
    public static IReadOnlyList<string> FindUnknownVariables(
        string? replacement,
        IReadOnlyCollection<string> knownVariables
    )
    {
        var result = new List<string>();

        if (replacement is null)
        {
            return result;
        }

        var known = new HashSet<string>(knownVariables ?? [], StringComparer.Ordinal);

        foreach (var (_, variable) in ParseTemplate(replacement))
        {
            if (variable is null || known.Contains(variable))
            {
                continue;
            }

            if (!result.Contains(variable, StringComparer.Ordinal))
            {
                result.Add(variable);
            }
        }

        return result;
    }

    /// <summary>
    /// Подставляет <c>{variable}</c> в готовую замену. <c>null</c> означает, что
    /// у переменной нет значения, и правило должно быть пропущено целиком:
    /// пустой идентификатор в ссылке хуже, чем отсутствие замены.
    /// </summary>
    public static string? ApplyVariables(
        string template,
        IReadOnlyDictionary<string, string?> variables
    )
    {
        if (template is null)
        {
            return null;
        }

        var builder = new StringBuilder(template.Length);

        foreach (var (literal, variable) in ParseTemplate(template))
        {
            if (variable is null)
            {
                builder.Append(literal);
                continue;
            }

            if (
                variables is null
                || !variables.TryGetValue(variable, out var value)
                || string.IsNullOrEmpty(value)
            )
            {
                return null;
            }

            builder.Append(value);
        }

        return builder.ToString();
    }

    private static List<LinkRuleDefinition> SelectRules(
        IReadOnlyList<LinkRuleDefinition> rules,
        LinkRulePlatform platform,
        LinkRuleContext context
    )
    {
        var selected = new List<LinkRuleDefinition>();

        foreach (var rule in rules)
        {
            if (rule is null || !rule.IsEnabled || (rule.Platforms & platform) == 0)
            {
                continue;
            }

            if (rule.IgnoreBots && context.IsAuthorBot)
            {
                continue;
            }

            if (!AppliesToChat(rule, platform, context.ChatId))
            {
                continue;
            }

            selected.Add(rule);
        }

        return selected.OrderBy(rule => rule.Order).ThenBy(rule => rule.Id).ToList();
    }

    private static bool AppliesToChat(
        LinkRuleDefinition rule,
        LinkRulePlatform platform,
        string chatId
    )
    {
        if (rule.ChatScope == LinkRuleChatScope.All)
        {
            return true;
        }

        var isListed = false;
        if (rule.Chats is not null)
        {
            foreach (var chat in rule.Chats)
            {
                if (
                    chat is not null
                    && chat.Platform == platform
                    && string.Equals(chat.ExternalId, chatId, StringComparison.Ordinal)
                )
                {
                    isListed = true;
                    break;
                }
            }
        }

        return rule.ChatScope == LinkRuleChatScope.Whitelist ? isListed : !isListed;
    }

    private static Regex? TryCreateRegex(string? pattern)
    {
        if (string.IsNullOrEmpty(pattern))
        {
            return null;
        }

        try
        {
            return new Regex(pattern, RegexOptions.CultureInvariant, DefaultRegexTimeout);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// Заменяет все совпадения в тексте. <c>false</c> — правило неприменимо
    /// (таймаут, битая группа в замене, отсутствующая переменная).
    /// </summary>
    private static bool TryReplace(
        LinkRuleDefinition rule,
        Regex regex,
        string text,
        IReadOnlyDictionary<string, string?> variables,
        List<(string Original, string Replaced)> values,
        out string updated
    )
    {
        updated = text;
        var replacement = rule.Replacement ?? string.Empty;
        var missing = false;

        try
        {
            var candidate = regex.Replace(
                text,
                match =>
                {
                    var replaced = BuildReplacement(match, replacement, variables);
                    if (replaced is null)
                    {
                        missing = true;
                        return match.Value;
                    }

                    values.Add((match.Value, replaced));
                    return replaced;
                }
            );

            if (missing)
            {
                return false;
            }

            updated = candidate;
            return true;
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>
    /// Проверяет, изменит ли значение одно из правил, идущих после текущего.
    /// Промежуточный адрес не публикуется: потребитель получает только то, что
    /// действительно окажется в тексте.
    /// </summary>
    private static bool IsChangedLater(
        string value,
        int ruleIndex,
        List<AppliedRule> applied,
        IReadOnlyDictionary<string, string?> variables
    )
    {
        var current = value;

        for (var index = ruleIndex + 1; index < applied.Count; index++)
        {
            var next = TryReplaceValue(applied[index], current, variables);
            if (next is not null)
            {
                current = next;
            }
        }

        return !string.Equals(current, value, StringComparison.Ordinal);
    }

    private static string? TryReplaceValue(
        AppliedRule rule,
        string value,
        IReadOnlyDictionary<string, string?> variables
    )
    {
        var replacement = rule.Definition.Replacement ?? string.Empty;
        var missing = false;

        try
        {
            var candidate = rule.Regex.Replace(
                value,
                match =>
                {
                    var replaced = BuildReplacement(match, replacement, variables);
                    if (replaced is null)
                    {
                        missing = true;
                        return match.Value;
                    }

                    return replaced;
                }
            );

            return missing ? null : candidate;
        }
        catch (RegexMatchTimeoutException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// Собирает замену для одного совпадения: <c>{name}</c> берётся из контекста,
    /// <c>$1</c> разворачивается по совпадению.
    /// </summary>
    /// <remarks>
    /// Группы разворачиваются внутри литеральных частей шаблона, а значения
    /// переменных вставляются как есть. Иначе текст, захваченный группой (или
    /// чужое имя пользователя), разбирался бы повторно и мог внедрить
    /// <c>{chatId}</c> или <c>$1</c> в опубликованную ссылку.
    /// </remarks>
    private static string? BuildReplacement(
        Match match,
        string template,
        IReadOnlyDictionary<string, string?> variables
    )
    {
        var builder = new StringBuilder(template.Length);

        foreach (var (literal, variable) in ParseTemplate(template))
        {
            if (variable is null)
            {
                if (literal.Length > 0)
                {
                    builder.Append(match.Result(literal));
                }

                continue;
            }

            if (
                variables is null
                || !variables.TryGetValue(variable, out var value)
                || string.IsNullOrEmpty(value)
            )
            {
                return null;
            }

            builder.Append(value);
        }

        return builder.ToString();
    }

    /// <summary>
    /// Разбирает шаблон на литералы и переменные. <c>{{</c> и <c>}}</c> дают
    /// литеральные скобки, одиночная незакрытая <c>{</c> остаётся текстом.
    /// </summary>
    private static IEnumerable<(string Literal, string? Variable)> ParseTemplate(string template)
    {
        var literal = new StringBuilder();

        for (var index = 0; index < template.Length; index++)
        {
            var character = template[index];

            if (character == '{')
            {
                if (index + 1 < template.Length && template[index + 1] == '{')
                {
                    literal.Append('{');
                    index++;
                    continue;
                }

                var end = template.IndexOf('}', index + 1);
                if (end < 0)
                {
                    literal.Append('{');
                    continue;
                }

                if (literal.Length > 0)
                {
                    yield return (literal.ToString(), null);
                    literal.Clear();
                }

                yield return (string.Empty, template.Substring(index + 1, end - index - 1));
                index = end;
                continue;
            }

            if (character == '}' && index + 1 < template.Length && template[index + 1] == '}')
            {
                literal.Append('}');
                index++;
                continue;
            }

            literal.Append(character);
        }

        if (literal.Length > 0)
        {
            yield return (literal.ToString(), null);
        }
    }

    private sealed record AppliedRule(
        LinkRuleDefinition Definition,
        Regex Regex,
        List<(string Original, string Replaced)> Values
    );
}
