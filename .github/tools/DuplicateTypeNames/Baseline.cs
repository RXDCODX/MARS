using System.Text.Json.Serialization;

internal sealed class Baseline
{
    public Baseline() { }

    public Baseline(int schemaVersion, List<BaselineGroup> groups)
    {
        SchemaVersion = schemaVersion;
        Groups = groups;
    }

    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; }

    [JsonPropertyName("groups")]
    public List<BaselineGroup> Groups { get; set; } = new();
}
