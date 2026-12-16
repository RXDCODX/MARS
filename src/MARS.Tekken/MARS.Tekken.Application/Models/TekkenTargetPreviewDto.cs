namespace MARS.Tekken.Application.Models;

public sealed class TekkenTargetPreviewDto
{
    public string TekkenId { get; set; } = string.Empty;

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
}
