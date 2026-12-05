using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SessionOptions = Microsoft.ML.OnnxRuntime.SessionOptions;

namespace MARS.TTS.Infrastructure.Onnx.Services.TTS;

// ============================================================================
// Helper class with utility functions
// ============================================================================

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class Helper
{
    // ============================================================================
    // Utility functions
    // ============================================================================

    private static readonly Regex SpeechLinkPattern = new(
        @"(?ix)
          \b(
              https?://[^\s<>()\[\]{}]+
              |
              www\.[^\s<>()\[\]{}]+
              |
              (?:[a-z0-9-]+\.)+[a-z]{2,}(?:/[^\s<>()\[\]{}]+)?
          )",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private static readonly Regex ParagraphRegex = new(
        @"\n\s*\n+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private static readonly Regex SentenceRegex = new(
        @"(?<!Mr\.|Mrs\.|Ms\.|Dr\.|Prof\.|Sr\.|Jr\.|Ph\.D\.|etc\.|e\.g\.|i\.e\.|vs\.|Inc\.|Ltd\.|Co\.|Corp\.|St\.|Ave\.|Blvd\.)(?<!\b[A-Z]\.)(?<=[.!?])\s+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private static readonly HashSet<string> CommonSecondLevelTlds = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "ac",
        "co",
        "com",
        "edu",
        "gov",
        "go",
        "mil",
        "ne",
        "net",
        "or",
        "org",
    };

    public static string NormalizeSpeechText(string text)
    {
        var result = text;

        if (!string.IsNullOrWhiteSpace(result))
        {
            result = SpeechLinkPattern.Replace(result, match => GetSiteNameFromLink(match.Value));
        }

        return result;
    }

    private static string GetSiteNameFromLink(string rawLink)
    {
        var result = rawLink.Trim();

        if (TryGetHostFromLink(result, out var host))
        {
            result = GetSiteNameFromHost(host);
        }

        return result;
    }

    private static bool TryGetHostFromLink(string rawLink, out string host)
    {
        var result = string.Empty;

        var link = rawLink.Trim().TrimEnd('.', ',', '!', '?', ';', ':', ')', ']', '}', '>');
        if (Uri.TryCreate(link, UriKind.Absolute, out var absoluteUri))
        {
            result = absoluteUri.Host;
        }
        else if (Uri.TryCreate($"https://{link}", UriKind.Absolute, out absoluteUri))
        {
            result = absoluteUri.Host;
        }

        host = result;
        return !string.IsNullOrWhiteSpace(host);
    }

    private static string GetSiteNameFromHost(string host)
    {
        var result = host.Trim('.').ToLowerInvariant();

        if (!string.IsNullOrWhiteSpace(result))
        {
            var labels = result.Split(
                '.',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );
            if (labels.Length == 1)
            {
                result = labels[0];
            }
            else if (
                labels.Length >= 3
                && labels[^1].Length == 2
                && CommonSecondLevelTlds.Contains(labels[^2])
            )
            {
                result = labels[^3];
            }
            else
            {
                result = labels[^2];
            }
        }

        return result;
    }

    public static float[][][] LengthToMask(long[] lengths, long maxLen = -1)
    {
        if (maxLen == -1)
        {
            maxLen = lengths.Max();
        }

        var mask = new float[lengths.Length][][];
        for (var i = 0; i < lengths.Length; i++)
        {
            mask[i] = new float[1][];
            mask[i][0] = new float[maxLen];
            for (var j = 0; j < maxLen; j++)
            {
                mask[i][0][j] = j < lengths[i] ? 1.0f : 0.0f;
            }
        }
        return mask;
    }

    public static float[][][] GetLatentMask(
        long[] wavLengths,
        int baseChunkSize,
        int chunkCompressFactor
    )
    {
        var latentSize = baseChunkSize * chunkCompressFactor;
        var latentLengths = wavLengths.Select(len => (len + latentSize - 1) / latentSize).ToArray();
        return LengthToMask(latentLengths);
    }

    // ============================================================================
    // ONNX model loading
    // ============================================================================

    public static InferenceSession LoadOnnx(string onnxPath, SessionOptions opts)
    {
        return new InferenceSession(onnxPath, opts);
    }

    public static (
        InferenceSession dp,
        InferenceSession textEnc,
        InferenceSession vectorEst,
        InferenceSession vocoder
    ) LoadOnnxAll(string onnxDir, SessionOptions opts)
    {
        var dpPath = Path.Combine(onnxDir, "duration_predictor.onnx");
        var textEncPath = Path.Combine(onnxDir, "text_encoder.onnx");
        var vectorEstPath = Path.Combine(onnxDir, "vector_estimator.onnx");
        var vocoderPath = Path.Combine(onnxDir, "vocoder.onnx");

        return (
            LoadOnnx(dpPath, opts),
            LoadOnnx(textEncPath, opts),
            LoadOnnx(vectorEstPath, opts),
            LoadOnnx(vocoderPath, opts)
        );
    }

    // ============================================================================
    // Configuration loading
    // ============================================================================

    public static Config LoadCfgs(string onnxDir)
    {
        var cfgPath = Path.Combine(onnxDir, "tts.json");
        var json = File.ReadAllText(cfgPath);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        return new Config
        {
            Ae = new Config.AeConfig
            {
                SampleRate = root.GetProperty("ae").GetProperty("sample_rate").GetInt32(),
                BaseChunkSize = root.GetProperty("ae").GetProperty("base_chunk_size").GetInt32(),
            },
            TTL = new Config.TTLConfig
            {
                ChunkCompressFactor = root.GetProperty("ttl")
                    .GetProperty("chunk_compress_factor")
                    .GetInt32(),
                LatentDim = root.GetProperty("ttl").GetProperty("latent_dim").GetInt32(),
            },
        };
    }

    public static UnicodeProcessor LoadTextProcessor(string onnxDir)
    {
        var unicodeIndexerPath = Path.Combine(onnxDir, "unicode_indexer.json");
        return new UnicodeProcessor(unicodeIndexerPath);
    }

    // ============================================================================
    // Voice style loading
    // ============================================================================

    public static Style LoadVoiceStyle(
        List<string> voiceStylePaths,
        bool verbose = false,
        ILogger? logger = null
    )
    {
        var bsz = voiceStylePaths.Count;

        // Read first file to get dimensions
        var firstJson = File.ReadAllText(voiceStylePaths[0]);
        using var firstDoc = JsonDocument.Parse(firstJson);
        var firstRoot = firstDoc.RootElement;

        var ttlDims = ParseInt64Array(firstRoot.GetProperty("style_ttl").GetProperty("dims"));
        var dpDims = ParseInt64Array(firstRoot.GetProperty("style_dp").GetProperty("dims"));

        var ttlDim1 = ttlDims[1];
        var ttlDim2 = ttlDims[2];
        var dpDim1 = dpDims[1];
        var dpDim2 = dpDims[2];

        // Pre-allocate arrays with full batch size
        var ttlSize = (int)(bsz * ttlDim1 * ttlDim2);
        var dpSize = (int)(bsz * dpDim1 * dpDim2);
        var ttlFlat = new float[ttlSize];
        var dpFlat = new float[dpSize];

        // Fill in the data
        for (var i = 0; i < bsz; i++)
        {
            var json = File.ReadAllText(voiceStylePaths[i]);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // Flatten data
            var ttlData3D = ParseFloat3DArray(root.GetProperty("style_ttl").GetProperty("data"));
            var ttlDataFlat = new List<float>();
            foreach (var batch in ttlData3D)
            {
                foreach (var row in batch)
                {
                    ttlDataFlat.AddRange(row);
                }
            }

            var dpData3D = ParseFloat3DArray(root.GetProperty("style_dp").GetProperty("data"));
            var dpDataFlat = new List<float>();
            foreach (var batch in dpData3D)
            {
                foreach (var row in batch)
                {
                    dpDataFlat.AddRange(row);
                }
            }

            // Copy to pre-allocated array
            var ttlOffset = (int)(i * ttlDim1 * ttlDim2);
            ttlDataFlat.CopyTo(ttlFlat, ttlOffset);

            var dpOffset = (int)(i * dpDim1 * dpDim2);
            dpDataFlat.CopyTo(dpFlat, dpOffset);
        }

        var ttlShape = new long[] { bsz, ttlDim1, ttlDim2 };
        var dpShape = new long[] { bsz, dpDim1, dpDim2 };

        if (verbose)
        {
            logger?.LogInformation("Loaded {Bsz} voice styles", bsz);
        }

        return new Style(ttlFlat, ttlShape, dpFlat, dpShape);
    }

    private static float[][][] ParseFloat3DArray(JsonElement element)
    {
        var result = new List<float[][]>();
        foreach (var batch in element.EnumerateArray())
        {
            var batch2D = new List<float[]>();
            foreach (var row in batch.EnumerateArray())
            {
                var rowData = new List<float>();
                foreach (var val in row.EnumerateArray())
                {
                    rowData.Add(val.GetSingle());
                }
                batch2D.Add(rowData.ToArray());
            }
            result.Add(batch2D.ToArray());
        }
        return result.ToArray();
    }

    private static long[] ParseInt64Array(JsonElement element)
    {
        var result = new List<long>();
        foreach (var val in element.EnumerateArray())
        {
            result.Add(val.GetInt64());
        }
        return result.ToArray();
    }

    // ============================================================================
    // TextToSpeech loading
    // ============================================================================

    public static TextToSpeech LoadTextToSpeech(
        string onnxDir,
        bool useGpu = false,
        ILogger? logger = null
    )
    {
        var opts = new SessionOptions();
        if (useGpu)
        {
            throw new NotImplementedException("GPU mode is not supported yet");
        }
        else
        {
            logger?.LogInformation("Using CPU for inference");
        }

        var cfgs = LoadCfgs(onnxDir);
        var (dpOrt, textEncOrt, vectorEstOrt, vocoderOrt) = LoadOnnxAll(onnxDir, opts);
        var textProcessor = LoadTextProcessor(onnxDir);

        return new TextToSpeech(cfgs, textProcessor, dpOrt, textEncOrt, vectorEstOrt, vocoderOrt);
    }

    // ============================================================================
    // WAV file writing
    // ============================================================================

    public static void WriteWavFile(string filename, float[] audioData, int sampleRate)
    {
        using var writer = new BinaryWriter(File.Open(filename, FileMode.Create));

        var numChannels = 1;
        var bitsPerSample = 16;
        var byteRate = sampleRate * numChannels * bitsPerSample / 8;
        var blockAlign = (short)(numChannels * bitsPerSample / 8);
        var dataSize = audioData.Length * bitsPerSample / 8;

        // RIFF header
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataSize);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));

        // fmt chunk
        writer.Write(Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16); // fmt chunk size
        writer.Write((short)1); // audio format (PCM)
        writer.Write((short)numChannels);
        writer.Write(sampleRate);
        writer.Write(byteRate);
        writer.Write(blockAlign);
        writer.Write((short)bitsPerSample);

        // data chunk
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(dataSize);

        // Write audio data
        foreach (var sample in audioData)
        {
            var clamped = Math.Max(-1.0f, Math.Min(1.0f, sample));
            var intSample = (short)(clamped * 32767);
            writer.Write(intSample);
        }
    }

    // ============================================================================
    // Tensor conversion utilities
    // ============================================================================

    public static DenseTensor<float> ArrayToTensor(float[][][] array, long[] dims)
    {
        var flat = new List<float>();
        foreach (var batch in array)
        {
            foreach (var row in batch)
            {
                flat.AddRange(row);
            }
        }
        return new DenseTensor<float>(flat.ToArray(), dims.Select(x => (int)x).ToArray());
    }

    public static DenseTensor<long> IntArrayToTensor(long[][] array, long[] dims)
    {
        var flat = new List<long>();
        foreach (var row in array)
        {
            flat.AddRange(row);
        }
        return new DenseTensor<long>(flat.ToArray(), dims.Select(x => (int)x).ToArray());
    }

    // ============================================================================
    // Timer utility
    // ============================================================================

    public static T Timer<T>(string name, Func<T> func, ILogger? logger = null)
    {
        var start = DateTime.Now;
        logger?.LogInformation("{Name}...", name);
        var result = func();
        var elapsed = (DateTime.Now - start).TotalSeconds;
        logger?.LogInformation("  -> {Name} completed in {Elapsed:F2} sec", name, elapsed);
        return result;
    }

    public static string SanitizeFilename(string text, int maxLen)
    {
        var result = new StringBuilder();
        var count = 0;
        foreach (var c in text)
        {
            if (count >= maxLen)
                break;
            if (char.IsLetterOrDigit(c))
            {
                result.Append(c);
            }
            else
            {
                result.Append('_');
            }
            count++;
        }
        return result.ToString();
    }

    // ============================================================================
    // Chunk text
    // ============================================================================

    public static List<string> ChunkText(string text, int maxLen = 300)
    {
        var chunks = new List<string>();

        // Split by paragraph (two or more newlines)
        var paragraphs = ParagraphRegex
            .Split(text.Trim())
            .Select(p => p.Trim())
            .Where(p => !string.IsNullOrEmpty(p))
            .ToList();

        foreach (var paragraph in paragraphs)
        {
            var sentences = SentenceRegex.Split(paragraph);
            var currentChunk = new StringBuilder();

            foreach (var sentence in sentences)
            {
                if (string.IsNullOrEmpty(sentence))
                    continue;

                if (currentChunk.Length + sentence.Length + 1 <= maxLen)
                {
                    if (currentChunk.Length > 0)
                    {
                        currentChunk.Append(' ');
                    }
                    currentChunk.Append(sentence);
                }
                else
                {
                    if (currentChunk.Length > 0)
                    {
                        chunks.Add(currentChunk.ToString().Trim());
                        currentChunk.Clear();
                    }
                    currentChunk.Append(sentence);
                }
            }

            if (currentChunk.Length > 0)
            {
                chunks.Add(currentChunk.ToString().Trim());
            }
        }

        // If no chunks were created, return the original text
        if (chunks.Count == 0)
        {
            chunks.Add(text.Trim());
        }

        return chunks;
    }
}
