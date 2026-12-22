using Acornima;
using Acornima.Ast;
using MARS.Commands.Application.Services.TekkenFrameData;
using Microsoft.Extensions.Logging;

namespace MARS.Commands.Infrastructure.Services.TekkenFrameData;

/// <summary>
/// Достаёт из AST JS-чанков Okizeme статические объекты стоек и display-имён.
/// Не зависит от имён чанков, размера файлов, module id и имён переменных.
/// </summary>
internal sealed class OkizemeMetadataParser(ILogger? logger = null)
{
    public TekkenFrameMetadataCandidate Parse(
        IEnumerable<string> scripts,
        IReadOnlyCollection<string> rosterSlugs
    )
    {
        var scriptList = scripts as IReadOnlyCollection<string> ?? scripts.ToList();
        var knownSlugs = new HashSet<string>(rosterSlugs, StringComparer.OrdinalIgnoreCase);
        var displayMaps = new List<Dictionary<string, string>>();
        var stanceMaps = new List<Dictionary<string, List<TekkenStanceDefinition>>>();
        var skippedScripts = 0;
        Exception? lastParseError = null;

        foreach (var script in scriptList)
        {
            Program program;

            try
            {
                program = new Parser().ParseScript(script);
            }
            catch (Exception ex)
            {
                // Невалидный чанк не должен ломать разбор остальных.
                skippedScripts++;
                lastParseError = ex;
                continue;
            }

            Walk(program, knownSlugs, displayMaps, stanceMaps);
        }

        if (skippedScripts > 0)
        {
            logger?.LogWarning(
                lastParseError,
                "Okizeme: пропущено невалидных JS-чанков при разборе метаданных: {Skipped}/{Total}",
                skippedScripts,
                scriptList.Count
            );
        }

        var result = new TekkenFrameMetadataCandidate();
        var bestDisplay = displayMaps
            .OrderByDescending(map => ScoreDisplayMap(map, knownSlugs))
            .ThenByDescending(map => map.Count)
            .FirstOrDefault();

        if (bestDisplay is not null)
        {
            result.DisplayNames = new Dictionary<string, string>(
                bestDisplay,
                StringComparer.OrdinalIgnoreCase
            );
        }

        foreach (var map in stanceMaps)
        {
            foreach (var pair in map)
            {
                if (
                    !result.Stances.TryGetValue(pair.Key, out var existing)
                    || pair.Value.Count > existing.Count
                )
                {
                    result.Stances[pair.Key] = pair.Value;
                }
            }
        }

        return result;
    }

    private static void Walk(
        Node node,
        HashSet<string> knownSlugs,
        List<Dictionary<string, string>> displayMaps,
        List<Dictionary<string, List<TekkenStanceDefinition>>> stanceMaps
    )
    {
        if (node is ObjectExpression obj)
        {
            TryExtractDisplayMap(obj, displayMaps);
            TryExtractStanceMap(obj, stanceMaps);
        }

        foreach (var child in node.ChildNodes)
        {
            Walk(child, knownSlugs, displayMaps, stanceMaps);
        }
    }

    private static void TryExtractStanceMap(
        ObjectExpression obj,
        List<Dictionary<string, List<TekkenStanceDefinition>>> maps
    )
    {
        var map = new Dictionary<string, List<TekkenStanceDefinition>>(
            StringComparer.OrdinalIgnoreCase
        );

        foreach (var property in obj.Properties.OfType<Property>())
        {
            var key = GetKey(property.Key);

            if (key is null || property.Value is not ArrayExpression array)
            {
                continue;
            }

            var stances = new List<TekkenStanceDefinition>();

            foreach (var item in array.ChildNodes.OfType<ObjectExpression>())
            {
                if (TryReadStance(item, out var stance))
                {
                    stances.Add(stance);
                }
            }

            if (stances.Count > 0)
            {
                map[key] = stances;
            }
        }

        if (map.Count > 0)
        {
            maps.Add(map);
        }
    }

    private static void TryExtractDisplayMap(
        ObjectExpression obj,
        List<Dictionary<string, string>> maps
    )
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var property in obj.Properties.OfType<Property>())
        {
            var key = GetKey(property.Key);

            if (key is null || key.Length > 64)
            {
                continue;
            }

            if (property.Value is Literal { Value: string value } && value.Length > 0)
            {
                map[key] = value;
            }
        }

        if (map.Count > 0)
        {
            maps.Add(map);
        }
    }

    private static bool TryReadStance(ObjectExpression obj, out TekkenStanceDefinition stance)
    {
        string? abbr = null;
        string? name = null;
        string? input = null;

        foreach (var property in obj.Properties.OfType<Property>())
        {
            var key = GetKey(property.Key);

            if (key is null)
            {
                continue;
            }

            if (key.Equals("abbr", StringComparison.OrdinalIgnoreCase))
            {
                abbr = ReadString(property.Value);
            }
            else if (
                key.Equals("desc", StringComparison.OrdinalIgnoreCase)
                || key.Equals("description", StringComparison.OrdinalIgnoreCase)
            )
            {
                name = ReadString(property.Value);
            }
            else if (key.Equals("input", StringComparison.OrdinalIgnoreCase))
            {
                input = ReadString(property.Value);
            }
        }

        if (string.IsNullOrWhiteSpace(abbr) || string.IsNullOrWhiteSpace(name))
        {
            stance = default!;
            return false;
        }

        stance = new TekkenStanceDefinition
        {
            Abbr = abbr.Trim(),
            Name = name.Trim(),
            Input = input?.Trim(),
        };
        return true;
    }

    private static string? GetKey(Node? node) =>
        node switch
        {
            Identifier identifier => identifier.Name,
            Literal { Value: string value } => value,
            _ => null,
        };

    private static string? ReadString(Node node) =>
        node switch
        {
            Literal { Value: string value } => value,
            TemplateLiteral template when template.Quasis.Count == 1 => template
                .Quasis[0]
                .Value
                .Cooked,
            _ => null,
        };

    private static int ScoreDisplayMap(
        Dictionary<string, string> map,
        HashSet<string> knownSlugs
    ) =>
        map.Keys.Count(key =>
            knownSlugs.Contains(key)
            || knownSlugs.Contains(key.Replace('-', ' '))
            || knownSlugs.Contains(key.Replace(' ', '-'))
        );
}
