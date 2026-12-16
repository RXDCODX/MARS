using MARS.Commands.Domain.Entities;

namespace MARS.Commands.Application.Services.TekkenFrameData;

public sealed class TekkenFrameDataLookupResult
{
    public TekkenFrameDataLookupStatus Status { get; set; }
    public TekkenCharacter? Character { get; set; }
    public TekkenMove? Move { get; set; }
}
