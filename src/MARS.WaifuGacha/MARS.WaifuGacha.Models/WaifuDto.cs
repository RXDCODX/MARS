namespace MARS.WaifuGacha.Models;

public sealed record WaifuDto
{
    public required string ShikiId { get; init; }

    public required string Name { get; init; }

    public long Age { get; init; }

    public string? Anime { get; init; }

    public string? Manga { get; init; }

    public DateTime WhenAdded { get; init; }

    public DateTime LastOrder { get; init; }

    public int OrderCount { get; init; }

    public bool IsPrivated { get; init; }

    public required string ImageUrl { get; init; }

    public Guid? AudioId { get; init; }

    public string? AudioName { get; init; }

    public bool IsMerged { get; init; }

    public bool IsAdded { get; init; }
}
