using System.IO;
using MARS.TTS.Application.Models;
using Microsoft.Extensions.Options;

namespace MARS.TTS.Infrastructure.Onnx.Services;

public sealed class TtsAssetsValidator : IValidateOptions<TtsAssetsOptions>
{
    private const string LfsPointerHeader = "version https://git-lfs.github.com/spec/v1";

    private static readonly string[] RequiredOnnxFiles =
    [
        "tts.json",
        "unicode_indexer.json",
        "duration_predictor.onnx",
        "text_encoder.onnx",
        "vector_estimator.onnx",
        "vocoder.onnx",
    ];

    private static readonly string[] RequiredVoiceStyles =
    [
        "M1",
        "M2",
        "M3",
        "M4",
        "M5",
        "F1",
        "F2",
        "F3",
        "F4",
        "F5",
    ];

    public ValidateOptionsResult Validate(string? name, TtsAssetsOptions options)
    {
        if (options is null)
        {
            return ValidateOptionsResult.Fail("Tts assets options are not configured.");
        }

        var errors = new List<string>();

        foreach (var file in RequiredOnnxFiles)
        {
            var path = Path.Combine(options.OnnxDirectory, file);
            ValidateFile(
                path,
                file,
                errors,
                isOnnxModel: file.EndsWith(".onnx", StringComparison.Ordinal)
            );
        }

        foreach (var style in RequiredVoiceStyles)
        {
            var relative = $"{style}.json";
            var path = Path.Combine(options.VoiceStylesDirectory, relative);
            ValidateFile(path, $"voice_styles/{relative}", errors, isOnnxModel: false);
        }

        return errors.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(string.Join("; ", errors));
    }

    private static void ValidateFile(
        string path,
        string displayName,
        List<string> errors,
        bool isOnnxModel
    )
    {
        if (!File.Exists(path))
        {
            errors.Add($"Missing TTS asset '{displayName}' at '{path}'.");
            return;
        }

        var info = new FileInfo(path);
        if (info.Length == 0)
        {
            errors.Add($"TTS asset '{displayName}' at '{path}' is empty.");
            return;
        }

        if (!isOnnxModel || !path.EndsWith(".onnx", StringComparison.Ordinal))
        {
            return;
        }

        // Git LFS pointer files are small text files; baking them instead of the
        // real weights makes ONNX Runtime fail with a cryptic protobuf error.
        if (info.Length < 1024)
        {
            errors.Add(
                $"TTS asset '{displayName}' at '{path}' is suspiciously small ({info.Length} bytes) and may be a Git LFS pointer."
            );
            return;
        }

        try
        {
            using var stream = File.OpenRead(path);
            var buffer = new byte[Math.Min(128, (int)stream.Length)];
            var read = stream.Read(buffer, 0, buffer.Length);
            var header = System.Text.Encoding.ASCII.GetString(buffer, 0, read);
            if (header.StartsWith(LfsPointerHeader, StringComparison.Ordinal))
            {
                errors.Add(
                    $"TTS asset '{displayName}' at '{path}' is a Git LFS pointer, not the real model. Enable lfs: true in checkout."
                );
            }
        }
        catch (IOException ex)
        {
            errors.Add($"Cannot read TTS asset '{displayName}' at '{path}': {ex.Message}");
        }
    }
}
