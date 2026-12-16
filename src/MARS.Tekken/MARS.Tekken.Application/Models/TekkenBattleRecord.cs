namespace MARS.Tekken.Application.Models;

public sealed record TekkenBattleRecord(
    string BattleId,
    DateTimeOffset BattleAtUtc,
    bool IsWin,
    string? CharaId,
    string? OpponentPolarisId,
    string? OpponentName
);
