namespace MARS.Tekken.Application.Models;

public sealed class TekkenTargetDto
{
    public string TekkenId { get; set; } = string.Empty;

    public string DisplayTekkenId { get; set; } = string.Empty;

    public string PlayerName { get; set; } = string.Empty;

    public string? SteamNickname { get; set; }

    public int Platform { get; set; }

    public string PlatformLabel { get; set; } = string.Empty;

    public string? AvatarUrl { get; set; }

    public string? MainCharaId { get; set; }

    public string? MainCharaName { get; set; }

    public int? MainCharaRank { get; set; }

    public string? MainCharaRankName { get; set; }

    public int? MainCharaRankPoint { get; set; }
}
