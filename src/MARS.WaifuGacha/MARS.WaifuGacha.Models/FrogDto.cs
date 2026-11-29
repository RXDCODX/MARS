namespace MARS.WaifuGacha.Models;

public sealed record FrogDto
{
    public int Pid { get; init; }

    public required string CommonName { get; init; }

    public required string ScientificName { get; init; }

    public string? Family { get; init; }

    public string? RussianName { get; init; }

    public required string ThumbnailUrl { get; init; }

    public string? Size { get; init; }

    public string? Status { get; init; }

    public string? Category { get; init; }

    public string? Habits { get; init; }

    public DateTime WhenAdded { get; init; }

    public DateTime LastOrder { get; init; }

    public int OrderCount { get; init; }
}
