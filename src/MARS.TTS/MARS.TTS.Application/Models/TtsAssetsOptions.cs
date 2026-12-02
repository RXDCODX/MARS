using System.IO;

namespace MARS.TTS.Application.Models;

/// <summary>
/// Корень каталога с ONNX-моделями и пресетами голосов TTS.
/// Значение по умолчанию разрешается относительно ContentRootPath хоста.
/// </summary>
public sealed class TtsAssetsOptions
{
    public string AssetsRoot { get; set; } = "assets";

    public string OnnxDirectory => Path.Combine(AssetsRoot, "onnx");

    public string VoiceStylesDirectory => Path.Combine(AssetsRoot, "voice_styles");

    public static string ResolveRoot(string? configured, string contentRoot)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            configured = "assets";
        }

        return Path.IsPathRooted(configured)
            ? configured
            : Path.GetFullPath(configured, contentRoot);
    }
}
