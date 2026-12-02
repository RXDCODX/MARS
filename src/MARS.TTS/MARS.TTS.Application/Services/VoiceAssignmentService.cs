using System.Security.Cryptography;
using MARS.TTS.Application.Models;
using Microsoft.Extensions.Options;

namespace MARS.TTS.Application.Services;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class VoiceAssignmentService
{
    private static readonly string[] StyleKeys =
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

    private static readonly Dictionary<string, string> DisplayNames = new(StringComparer.Ordinal)
    {
        ["M1"] = "Миша",
        ["M2"] = "Сергей",
        ["M3"] = "Алексей",
        ["M4"] = "Дмитрий",
        ["M5"] = "Андрей",
        ["F1"] = "Елена",
        ["F2"] = "Ольга",
        ["F3"] = "Наталья",
        ["F4"] = "Татьяна",
        ["F5"] = "Мария",
    };

    private readonly string _voiceStylesDirectory;
    private readonly Dictionary<string, string> _overrides = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);

    public VoiceAssignmentService(IOptions<TtsAssetsOptions> options)
    {
        _voiceStylesDirectory = options.Value.VoiceStylesDirectory;
    }

    public (string StylePath, string DisplayName, bool IsNew) Resolve(string twitchId)
    {
        var styleKey = _overrides.TryGetValue(twitchId, out var ov) ? ov : Deterministic(twitchId);
        var name = DisplayNames.TryGetValue(styleKey, out var dn) ? dn : styleKey;
        var isNew = _seen.Add(twitchId);
        return (Path.Combine(_voiceStylesDirectory, $"{styleKey}.json"), name, isNew);
    }

    public string Reassign(string twitchId)
    {
        var idx = Random.Shared.Next(StyleKeys.Length);
        var key = StyleKeys[idx];
        _overrides[twitchId] = key;
        return DisplayNames.TryGetValue(key, out var dn) ? dn : key;
    }

    private static string Deterministic(string twitchId)
    {
        var hash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(twitchId));
        var idx = BitConverter.ToInt32(hash, 0) & int.MaxValue;
        return StyleKeys[idx % StyleKeys.Length];
    }

    public static IReadOnlyList<string> AllStyles => StyleKeys;
}
