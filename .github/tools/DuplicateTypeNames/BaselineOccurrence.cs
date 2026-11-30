using System.Text.Json.Serialization;

internal sealed class BaselineOccurrence
{
    [JsonPropertyName("fullName")]
    public required string FullName { get; set; }

    [JsonPropertyName("path")]
    public required string Path { get; set; }

    [JsonPropertyName("line")]
    public required int Line { get; set; }
}
