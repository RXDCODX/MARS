internal sealed class DuplicateGroup
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required int Arity { get; init; }
    public required string DisplayName { get; init; }
    public required List<Occurrence> Occurrences { get; init; }
}
