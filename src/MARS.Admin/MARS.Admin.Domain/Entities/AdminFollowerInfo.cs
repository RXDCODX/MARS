using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MARS.Admin.Domain.Entities;

/// <summary>
/// Информация о фоловере канала
/// </summary>
// TODO(#0): rename duplicate model/contract; see <see cref="MARS.Twitch.Domain.Entities.FollowerInfo"/>.
public class AdminFollowerInfo
{
    [Key]
    [Required]
    public required string UserId { get; init; }

    [ForeignKey(nameof(UserId))]
    public AdminTwitchUser? AdminTwitchUser { get; set; }
}
