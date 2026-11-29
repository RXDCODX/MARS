using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MARS.MediaStorage.Domain.Entities;

// TODO(#0): rename duplicate model/contract; see <see cref="MARS.Alerts.Application.TwitchRewards.Models.MemeType"/>.
public class MemeType
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Required]
    [MaxLength(50)]
    public required string Name { get; set; }

    [Required]
    [MaxLength(int.MaxValue)]
    public required string FolderPath { get; set; }
}
