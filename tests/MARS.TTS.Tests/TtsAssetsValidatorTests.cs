using MARS.TTS.Application.Models;
using MARS.TTS.Infrastructure.Onnx.Services;

namespace MARS.TTS.Tests;

public class TtsAssetsValidatorTests
{
    private static readonly string[] OnnxFiles =
    [
        "tts.json",
        "unicode_indexer.json",
        "duration_predictor.onnx",
        "text_encoder.onnx",
        "vector_estimator.onnx",
        "vocoder.onnx",
    ];

    private static readonly string[] VoiceStyles =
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

    [Fact]
    public void Validate_AcceptsCompleteAssetTree()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        CreateValidTree(root);

        var options = new TtsAssetsOptions { AssetsRoot = root };
        var result = new TtsAssetsValidator().Validate(null, options);

        Assert.True(result.Succeeded, result.FailureMessage);
    }

    [Fact]
    public void Validate_FailsWhenTtsJsonIsMissing()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        CreateValidTree(root);
        File.Delete(Path.Combine(root, "onnx", "tts.json"));

        var options = new TtsAssetsOptions { AssetsRoot = root };
        var result = new TtsAssetsValidator().Validate(null, options);

        Assert.False(result.Succeeded);
        Assert.Contains("tts.json", result.FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_FailsWhenOnnxFileIsLfsPointer()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        CreateValidTree(root);
        File.WriteAllText(
            Path.Combine(root, "onnx", "vocoder.onnx"),
            "version https://git-lfs.github.com/spec/v1\noid sha256:abc\nsize 100\n"
        );

        var options = new TtsAssetsOptions { AssetsRoot = root };
        var result = new TtsAssetsValidator().Validate(null, options);

        Assert.False(result.Succeeded);
        Assert.Contains("Git LFS pointer", result.FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_FailsWhenVoiceStyleIsMissing()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        CreateValidTree(root);
        File.Delete(Path.Combine(root, "voice_styles", "F5.json"));

        var options = new TtsAssetsOptions { AssetsRoot = root };
        var result = new TtsAssetsValidator().Validate(null, options);

        Assert.False(result.Succeeded);
        Assert.Contains("F5.json", result.FailureMessage, StringComparison.Ordinal);
    }

    private static void CreateValidTree(string root)
    {
        var onnxDir = Path.Combine(root, "onnx");
        var stylesDir = Path.Combine(root, "voice_styles");
        Directory.CreateDirectory(onnxDir);
        Directory.CreateDirectory(stylesDir);

        foreach (var file in OnnxFiles)
        {
            var content = file.EndsWith(".onnx", StringComparison.Ordinal)
                ? new string('x', 2048)
                : "{}";
            File.WriteAllText(Path.Combine(onnxDir, file), content);
        }

        foreach (var style in VoiceStyles)
        {
            File.WriteAllText(Path.Combine(stylesDir, $"{style}.json"), "{}");
        }
    }
}
