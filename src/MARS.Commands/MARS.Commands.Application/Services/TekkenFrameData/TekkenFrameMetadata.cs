namespace MARS.Commands.Application.Services.TekkenFrameData;

/// <summary>
/// Метаданные сайта Okizeme, отсутствующие в API мувов: display-имена и
/// справочник стоек по персонажам.
/// </summary>
public sealed class TekkenFrameMetadata
{
    public Dictionary<string, string> DisplayNames { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, List<TekkenStanceDefinition>> Stances { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);
}
