using MARS.Commands.Application.Services.TekkenFrameData;

namespace MARS.Commands.Infrastructure.Services.TekkenFrameData;

internal sealed class TekkenFrameMetadataCandidate
{
    public Dictionary<string, string> DisplayNames { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, List<TekkenStanceDefinition>> Stances { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);
}
