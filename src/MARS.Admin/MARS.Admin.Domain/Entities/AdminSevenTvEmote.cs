using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MARS.Admin.Domain.Entities;

// TODO(#0): rename duplicate model/contract; see <see cref="MARS.Twitch.Domain.Entities.SevenTvEmote"/>.
[Table("SevenTvEmotes")]
public class AdminSevenTvEmote
{
    [Key]
    [MaxLength(100)]
    public required string Name { get; set; }

    public DateTime LoadedAt { get; set; } = DateTime.Now;
}
