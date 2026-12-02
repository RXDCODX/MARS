using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SessionOptions = Microsoft.ML.OnnxRuntime.SessionOptions;

namespace MARS.TTS.Infrastructure.Onnx.Services.TTS;

// ============================================================================
// Unicode text processor
// ============================================================================

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class UnicodeProcessor
{
    private readonly Dictionary<int, long> _indexer;

    public UnicodeProcessor(string unicodeIndexerPath)
    {
        var json = File.ReadAllText(unicodeIndexerPath);
        var indexerArray =
            JsonSerializer.Deserialize<long[]>(json)
            ?? throw new Exception("Failed to load indexer");
        _indexer = new Dictionary<int, long>();
        for (var i = 0; i < indexerArray.Length; i++)
        {
            _indexer[i] = indexerArray[i];
        }
    }

    private static string RemoveEmojis(string text)
    {
        var result = new StringBuilder();
        for (var i = 0; i < text.Length; i++)
        {
            int codePoint;
            if (
                char.IsHighSurrogate(text[i])
                && i + 1 < text.Length
                && char.IsLowSurrogate(text[i + 1])
            )
            {
                // Get the full code point from surrogate pair
                codePoint = char.ConvertToUtf32(text[i], text[i + 1]);
                i++; // Skip the low surrogate
            }
            else
            {
                codePoint = text[i];
            }

            // Check if code point is in emoji ranges
            var isEmoji =
                codePoint is >= 0x1F600 and <= 0x1F64F
                || codePoint is >= 0x1F300 and <= 0x1F5FF
                || codePoint is >= 0x1F680 and <= 0x1F6FF
                || codePoint is >= 0x1F700 and <= 0x1F77F
                || codePoint is >= 0x1F780 and <= 0x1F7FF
                || codePoint is >= 0x1F800 and <= 0x1F8FF
                || codePoint is >= 0x1F900 and <= 0x1F9FF
                || codePoint is >= 0x1FA00 and <= 0x1FA6F
                || codePoint is >= 0x1FA70 and <= 0x1FAFF
                || codePoint is >= 0x2600 and <= 0x26FF
                || codePoint is >= 0x2700 and <= 0x27BF
                || codePoint is >= 0x1F1E6 and <= 0x1F1FF;

            if (!isEmoji)
            {
                if (codePoint > 0xFFFF)
                {
                    // Add back as surrogate pair
                    result.Append(char.ConvertFromUtf32(codePoint));
                }
                else
                {
                    result.Append((char)codePoint);
                }
            }
        }
        return result.ToString();
    }

    private string PreprocessText(string text, string lang)
    {
        // TODO: Need advanced normalizer for better performance
        text = text.Normalize(NormalizationForm.FormKD);

        // Remove emojis (wide Unicode range)
        // C# doesn't support \u{...} syntax in regex, so we use character filtering instead
        text = RemoveEmojis(text);

        // Replace various dashes and symbols
        var replacements = new Dictionary<string, string>
        {
            { "–", "-" }, // en dash
            { "‑", "-" }, // non-breaking hyphen
            { "—", "-" }, // em dash
            { "_", " " }, // underscore
            { "\u201C", "\"" }, // left double quote
            { "\u201D", "\"" }, // right double quote
            { "\u2018", "'" }, // left single quote
            { "\u2019", "'" }, // right single quote
            { "´", "'" }, // acute accent
            { "`", "'" }, // grave accent
            { "[", " " }, // left bracket
            { "]", " " }, // right bracket
            { "|", " " }, // vertical bar
            { "/", " " }, // slash
            { "#", " " }, // hash
            { "→", " " }, // right arrow
            { "←", " " }, // left arrow
        };

        foreach (var kvp in replacements)
        {
            text = text.Replace(kvp.Key, kvp.Value);
        }

        // Remove special symbols
        text = Regex.Replace(text, @"[♥☆♡©\\]", "");

        // Replace known expressions
        var exprReplacements = new Dictionary<string, string>
        {
            { "@", " at " },
            { "e.g.,", "for example, " },
            { "i.e.,", "that is, " },
        };

        foreach (var kvp in exprReplacements)
        {
            text = text.Replace(kvp.Key, kvp.Value);
        }

        // Fix spacing around punctuation
        text = Regex.Replace(text, @" ,", ",");
        text = Regex.Replace(text, @" \.", ".");
        text = Regex.Replace(text, @" !", "!");
        text = Regex.Replace(text, @" \?", "?");
        text = Regex.Replace(text, @" ;", ";");
        text = Regex.Replace(text, @" :", ":");
        text = Regex.Replace(text, @" '", "'");

        // Remove duplicate quotes
        while (text.Contains("\"\""))
        {
            text = text.Replace("\"\"", "\"");
        }
        while (text.Contains("''"))
        {
            text = text.Replace("''", "'");
        }
        while (text.Contains("``"))
        {
            text = text.Replace("``", "`");
        }

        // Remove extra spaces
        text = Regex.Replace(text, @"\s+", " ").Trim();

        // If text doesn't end with punctuation, quotes, or closing brackets, add a period
        if (!Regex.IsMatch(text, @"[.!?;:,'\u0022\u201C\u201D\u2018\u2019)\]}…。」』】〉》›»]$"))
        {
            text += ".";
        }

        // Validate language
        if (!TtsLanguages.Available.Contains(lang))
        {
            throw new ArgumentException(
                $"Invalid language: {lang}. Available: {string.Join(", ", TtsLanguages.Available)}"
            );
        }

        // Wrap text with language tags
        text = $"<{lang}>" + text + $"</{lang}>";

        return text;
    }

    private static int[] TextToUnicodeValues(string text)
    {
        return text.Select(c => (int)c).ToArray();
    }

    private static float[][][] GetTextMask(long[] textIdsLengths)
    {
        return Helper.LengthToMask(textIdsLengths);
    }

    public (long[][] textIds, float[][][] textMask) Call(
        List<string> textList,
        List<string> langList
    )
    {
        var processedTexts = textList.Select((t, i) => PreprocessText(t, langList[i])).ToList();
        var textIdsLengths = processedTexts.Select(t => (long)t.Length).ToArray();
        var maxLen = textIdsLengths.Max();

        var textIds = new long[textList.Count][];
        for (var i = 0; i < processedTexts.Count; i++)
        {
            textIds[i] = new long[maxLen];
            var unicodeVals = TextToUnicodeValues(processedTexts[i]);
            for (var j = 0; j < unicodeVals.Length; j++)
            {
                if (_indexer.TryGetValue(unicodeVals[j], out var val))
                {
                    textIds[i][j] = val;
                }
            }
        }

        var textMask = GetTextMask(textIdsLengths);
        return (textIds, textMask);
    }
}
