namespace MARS.WaifuGacha.Models;

public sealed record MikuTrackDto
{
    public Guid Id { get; init; }

    public int Number { get; init; }

    public required string Title { get; init; }

    public required string Artist { get; init; }

    public required string Url { get; init; }

    public string? ThumbnailUrl { get; init; }

    public DateTime CreatedAt { get; init; }
}
