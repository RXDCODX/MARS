namespace MARS.Commands.Application.Services.TekkenFrameData;

public sealed class TekkenSearchResponseDto
{
    public string Query { get; set; } = string.Empty;
    public string? CharacterSlug { get; set; }
    public string? CharacterName { get; set; }
    public int Total { get; set; }
    public int Limit { get; set; }
    public int Offset { get; set; }
    public TekkenSearchItemDto[] Items { get; set; } = [];
}
