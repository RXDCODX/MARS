using System.Text.Json.Serialization;

internal sealed class BaselineGroup
{
    [JsonPropertyName("key")]
    public required string Key { get; set; }

    [JsonPropertyName("name")]
    public required string Name { get; set; }

    [JsonPropertyName("arity")]
    public required int Arity { get; set; }

    [JsonPropertyName("category")]
    public string? Category { get; set; }

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }

    [JsonPropertyName("owner")]
    public string? Owner { get; set; }

    [JsonPropertyName("trackingIssue")]
    public string? TrackingIssue { get; set; }

    [JsonPropertyName("canonicalFullName")]
    public string? CanonicalFullName { get; set; }

    [JsonPropertyName("occurrences")]
    public List<BaselineOccurrence> Occurrences { get; set; } = new();
}
