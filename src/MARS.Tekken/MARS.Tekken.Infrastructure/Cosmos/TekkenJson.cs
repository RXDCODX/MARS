using System.Text;
using System.Text.Json;

namespace MARS.Tekken.Infrastructure.Cosmos;

/// <summary>Разбор JSON из Cosmos API с терпимостью к управляющим символам в никах.</summary>
internal static class TekkenJson
{
    public static JsonDocument Parse(string json)
    {
        var sanitized = EscapeControlCharacters(json);
        return JsonDocument.Parse(sanitized);
    }

    public static string? GetString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    public static int? GetInt(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out number))
        {
            return number;
        }

        return null;
    }

    public static long? GetLong(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String && long.TryParse(value.GetString(), out number))
        {
            return number;
        }

        return null;
    }

    private static string EscapeControlCharacters(string json)
    {
        var builder = new StringBuilder(json.Length);
        var inString = false;
        var escaped = false;

        foreach (var character in json)
        {
            if (inString)
            {
                if (escaped)
                {
                    builder.Append(character);
                    escaped = false;
                    continue;
                }

                if (character == '\\')
                {
                    builder.Append(character);
                    escaped = true;
                    continue;
                }

                if (character == '"')
                {
                    inString = false;
                    builder.Append(character);
                    continue;
                }

                if (character < 0x20)
                {
                    builder.Append("\\u");
                    builder.Append(((int)character).ToString("x4"));
                    continue;
                }
            }
            else if (character == '"')
            {
                inString = true;
            }

            builder.Append(character);
        }

        return builder.ToString();
    }
}
