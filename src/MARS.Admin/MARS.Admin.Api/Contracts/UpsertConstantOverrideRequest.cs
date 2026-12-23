namespace MARS.Admin.Api.Contracts;

public sealed record UpsertConstantOverrideRequest
{
    public required string Key { get; init; }
    public string? Value { get; init; }
    public string? Description { get; init; }
}
