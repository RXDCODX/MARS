namespace MARS.Tekken.Application.Models;

/// <summary>Ранг и очки одного персонажа из собственной сводки Tekken (opcode 100).</summary>
public sealed record TekkenCharacterRank(string CharaId, int? Rank, int? RankPoint);
