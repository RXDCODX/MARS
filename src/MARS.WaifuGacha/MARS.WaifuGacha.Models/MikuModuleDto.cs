namespace MARS.WaifuGacha.Models;

public sealed record MikuModuleDto
{
    public int PageId { get; init; }

    public required string Title { get; init; }

    public string? JapaneseName { get; init; }

    public string? Designer { get; init; }

    public required string ThumbnailUrl { get; init; }

    public string? Description { get; init; }

    public string? Songs { get; init; }

    public DateTime WhenAdded { get; init; }

    public DateTime LastOrder { get; init; }

    public int OrderCount { get; init; }
}
