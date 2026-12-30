namespace MARS.OBS.Tests.Support;

public sealed class FakeCdpTarget(
    string id,
    string type,
    string title,
    string url,
    string documentLocation
)
{
    public string Id { get; } = id;
    public string Type { get; set; } = type;
    public string Title { get; set; } = title;
    public string Url { get; set; } = url;
    public string DocumentLocation { get; set; } = documentLocation;
}
