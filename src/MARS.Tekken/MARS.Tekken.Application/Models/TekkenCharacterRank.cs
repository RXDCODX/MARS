namespace MARS.Tekken.Application.Models;

/// <summary>Ранг и очки одного персонажа из лидерборда друзей Tekken (opcode 2700).</summary>
public sealed record TekkenCharacterRank(string CharaId, int? Rank, int? RankPoint);
