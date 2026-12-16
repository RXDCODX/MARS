namespace MARS.Tekken.Application.Models;

public sealed class TekkenStatsDto
{
    public int Wins { get; set; }

    public int Losses { get; set; }

    public long PointsGained { get; set; }

    /// <summary>Положительная величина потерянных очков.</summary>
    public long PointsLost { get; set; }

    public long PointsBalance { get; set; }

    public int? CurrentRank { get; set; }

    public string? CurrentRankName { get; set; }

    public int? CurrentRankPoint { get; set; }
}
