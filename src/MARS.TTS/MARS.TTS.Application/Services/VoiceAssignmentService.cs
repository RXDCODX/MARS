using System.Security.Cryptography;
using MARS.TTS.Application.Ports;

namespace MARS.TTS.Application.Services;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class VoiceAssignmentService
{
    private static readonly string[] Styles =
    [
        "assets/voice_styles/M1.json",
        "assets/voice_styles/M2.json",
        "assets/voice_styles/M3.json",
        "assets/voice_styles/M4.json",
        "assets/voice_styles/M5.json",
        "assets/voice_styles/F1.json",
        "assets/voice_styles/F2.json",
        "assets/voice_styles/F3.json",
        "assets/voice_styles/F4.json",
        "assets/voice_styles/F5.json",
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

    private readonly Dictionary<string, string> _overrides = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);

    public (string StylePath, string DisplayName, bool IsNew) Resolve(string twitchId)
    {
        var styleKey = _overrides.TryGetValue(twitchId, out var ov) ? ov : Deterministic(twitchId);
        var name = DisplayNames.TryGetValue(styleKey, out var dn) ? dn : styleKey;
        var isNew = _seen.Add(twitchId);
        return ($"assets/voice_styles/{styleKey}.json", name, isNew);
    }

    public string Reassign(string twitchId)
    {
        var idx = Random.Shared.Next(Styles.Length);
        var key = Path.GetFileNameWithoutExtension(Styles[idx]);
        _overrides[twitchId] = key;
        return DisplayNames.TryGetValue(key, out var dn) ? dn : key;
    }

    private static string Deterministic(string twitchId)
    {
        var hash = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(twitchId));
        var idx = BitConverter.ToInt32(hash, 0) & int.MaxValue;
        return Path.GetFileNameWithoutExtension(Styles[idx % Styles.Length]);
    }

    public static IReadOnlyList<string> AllStyles => Styles;
}
