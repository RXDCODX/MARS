using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MARS.Twitch.Domain.Entities;

/// <summary>
/// Состояние последней синхронизации каталога эмодзи провайдера.
/// </summary>
[Table("EmoteProviderStates")]
public class EmoteProviderState
{
    [Key]
    [MaxLength(32)]
    public required string Provider { get; set; }

    public DateTime? LastSyncedAt { get; set; }

    public DateTime? LastAttemptAt { get; set; }

    [MaxLength(1000)]
    public string? LastError { get; set; }
}
