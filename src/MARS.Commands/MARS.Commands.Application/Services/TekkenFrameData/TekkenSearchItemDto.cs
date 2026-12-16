namespace MARS.Commands.Application.Services.TekkenFrameData;

public sealed class TekkenSearchItemDto
{
    public string CharacterSlug { get; set; } = string.Empty;
    public string CharacterName { get; set; } = string.Empty;
    public TekkenMoveDto Move { get; set; } = new();
}
