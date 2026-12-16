namespace MARS.Commands.Application.Services.TekkenFrameData;

/// <summary>
/// Стойка персонажа из Okizeme: сокращение, название и способ входа.
/// </summary>
public sealed class TekkenStanceDefinition
{
    public string Abbr { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Input { get; set; }
}
