using System.ComponentModel.DataAnnotations;

namespace MARS.SoundRequest.Domain.Entities;

// TODO(#0): rename duplicate model/contract; see <see cref="MARS.Admin.Domain.Entities.RootState"/>.
public class RootState
{
    [Key]
    public required string Name { get; set; }

    public string Value { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string TypeDescription { get; set; } = string.Empty;
}
