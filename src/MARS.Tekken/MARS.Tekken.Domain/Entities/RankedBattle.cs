namespace MARS.Tekken.Domain.Entities;

public sealed class RankedBattle
{
    public long Id { get; set; }

    public string BattleId { get; set; } = string.Empty;

    public string PolarisId { get; set; } = string.Empty;

    public DateTimeOffset BattleAtUtc { get; set; }

    public bool IsWin { get; set; }

    public string? CharaId { get; set; }

    public string? OpponentPolarisId { get; set; }

    public string? OpponentName { get; set; }
}
