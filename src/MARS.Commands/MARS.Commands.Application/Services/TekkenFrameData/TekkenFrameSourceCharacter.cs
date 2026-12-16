namespace MARS.Commands.Application.Services.TekkenFrameData;

/// <summary>
/// Персонаж в том виде, в каком его отдаёт источник истины (Okizeme sitemap).
/// </summary>
public sealed class TekkenFrameSourceCharacter
{
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string PageUrl { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
}
