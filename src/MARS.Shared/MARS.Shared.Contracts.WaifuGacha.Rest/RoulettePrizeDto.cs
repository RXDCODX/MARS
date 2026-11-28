namespace MARS.Shared.Contracts.WaifuGacha.Rest;

/// <summary>
/// Элемент каталога призов рулетки, используемый всеми roulette-оверлеями.
/// </summary>
public sealed record RoulettePrizeDto(string Id, string Image, string Text);
