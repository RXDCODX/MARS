using static MARS.Shared.Constants.Tekken.TrackedTargetConstants;

namespace MARS.Tekken.Domain.Entities;

/// <summary>Единственная активная цель слежки и последний снимок её профиля.</summary>
public sealed class TrackedTarget
{
    public int Id { get; set; } = SingletonId;

    public string PolarisId { get; set; } = string.Empty;

    public string DisplayTekkenId { get; set; } = string.Empty;

    public string PlayerName { get; set; } = string.Empty;

    public int Platform { get; set; }

    public string PlatformLabel { get; set; } = string.Empty;

    public string? SteamId64 { get; set; }

    public string? SteamNickname { get; set; }

    public string? AvatarUrl { get; set; }

    public string? MainCharaId { get; set; }

    public string? MainCharaName { get; set; }

    public int? MainCharaRank { get; set; }

    public string? MainCharaRankName { get; set; }

    public int? MainCharaRankPoint { get; set; }

    public int? TekkenPower { get; set; }

    /// <summary>Персонаж и очки, от которых считается следующая дельта.</summary>
    public string? BaselineCharaId { get; set; }

    public int? BaselineRankPoint { get; set; }

    public DateTimeOffset TrackingStartedAtUtc { get; set; }

    public DateTimeOffset? LastPolledAtUtc { get; set; }

    public DateTimeOffset? LastSuccessAtUtc { get; set; }

    public string? LastError { get; set; }
}
