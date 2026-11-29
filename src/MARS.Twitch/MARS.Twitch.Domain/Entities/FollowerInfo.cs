using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MARS.Twitch.Domain.Entities;

// TODO(#0): rename duplicate model/contract; see <see cref="MARS.Admin.Domain.Entities.FollowerInfo"/>.
public class FollowerInfo
{
    [Key]
    [Required]
    public required string UserId { get; init; }

    [ForeignKey(nameof(UserId))]
    public TwitchUser? TwitchUser { get; set; }
}
