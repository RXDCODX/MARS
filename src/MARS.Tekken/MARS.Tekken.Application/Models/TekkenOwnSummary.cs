namespace MARS.Tekken.Application.Models;

/// <summary>
/// Собственная сводка владельца Cosmos-сессии (opcode 100): содержит
/// <c>charaBattleList</c> с рангом и очками по каждому персонажу.
/// </summary>
public sealed record TekkenOwnSummary(
    string? PolarisId,
    IReadOnlyList<TekkenCharacterRank> Characters
);
