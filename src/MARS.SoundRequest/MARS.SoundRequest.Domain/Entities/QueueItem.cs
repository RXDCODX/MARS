using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MARS.SoundRequest.Domain.Entities;

public class QueueItem
{
    [Key]
    [Required]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public Guid Id { get; set; }

    [Required]
    public required Guid TrackId { get; set; }

    [ForeignKey(nameof(TrackId))]
    public BaseTrackInfo? Track { get; set; }

    [Required]
    public required int QueueOrder { get; set; }

    [MaxLength(50)]
    [Required]
    public required string RequestedByTwitchId { get; set; }

    [MaxLength(256)]
    public string RequestedByDisplayName { get; set; } = string.Empty;

    public DateTime RequestedAt { get; set; } = DateTime.Now;
}
