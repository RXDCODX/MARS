using MARS.Alerts.Models;

namespace MARS.Alerts.Models;

public readonly record struct RewardFingerprint(int Cost, string NormalizedEmoji)
{
    public override string ToString() => $"{Cost}:{NormalizedEmoji}";
}
