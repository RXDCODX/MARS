namespace MARS.WaifuGacha.Models;

public sealed record FumoDto
{
    public int MfcId { get; init; }

    public required string Name { get; init; }

    public required string Character { get; init; }

    public string? CharacterTranslit { get; init; }

    public string? Origin { get; init; }

    public required string ThumbnailUrl { get; init; }

    public double Rating { get; init; }

    public int RatingCount { get; init; }

    public DateTime WhenAdded { get; init; }

    public DateTime LastOrder { get; init; }

    public int OrderCount { get; init; }
}
