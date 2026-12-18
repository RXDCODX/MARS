namespace MARS.Twitch.Application.Models;

public class EmoteCatalogEntry
{
    public string Provider { get; set; } = string.Empty;
    public string Scope { get; set; } = string.Empty;
    public string EmoteId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Flags { get; set; }
    public bool Animated { get; set; }
    public bool ZeroWidth { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public string ContentType { get; set; } = string.Empty;
}
