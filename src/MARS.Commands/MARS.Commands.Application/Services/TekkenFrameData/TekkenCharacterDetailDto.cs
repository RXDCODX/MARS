namespace MARS.Commands.Application.Services.TekkenFrameData;

public sealed class TekkenCharacterDetailDto
{
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string[] Aliases { get; set; } = [];
    public bool HasImage { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public TekkenMoveDto[] Moves { get; set; } = [];
}
