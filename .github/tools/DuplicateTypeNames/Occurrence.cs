internal sealed class Occurrence
{
    public required string Name { get; init; }
    public required int Arity { get; init; }
    public required string FullName { get; init; }
    public required string Namespace { get; init; }
    public required string Path { get; init; }
    public required int Line { get; init; }
    public required string Key { get; init; }
    public string? Marker { get; init; }
    public required bool IsDuplicateCandidate { get; init; }
}
