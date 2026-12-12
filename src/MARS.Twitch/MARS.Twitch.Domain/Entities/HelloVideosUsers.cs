using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MARS.Twitch.Domain.Entities;

/// <summary>
/// Зритель, которому показывается приветственное видео.
/// </summary>
/// <remarks>
/// Помимо правил показа строка хранит состояние последней попытки: подтверждение
/// проигрывания приходит из MARS.Alerts отдельным событием, и только успешный
/// итог двигает <see cref="LastTimeNotif"/>. Провалы копят
/// <see cref="ConsecutiveFailures"/> и включают <see cref="CooldownUntil"/>,
/// чтобы сломанный оверлей не превращал каждое сообщение в новый показ.
/// </remarks>
public class HelloVideosUsers
{
    [Key]
    [Required]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public Guid Id { get; set; }

    [Required]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public required string TwitchId { get; set; }

    [ForeignKey(nameof(TwitchId))]
    public TwitchUserEntity? TwitchUser { get; set; }

    public DateTime LastTimeNotif { get; set; }

    [Required]
    public Guid MediaInfoId { get; set; }

    /// <summary>Участвует ли зритель в hello-video.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Момент последней отправки алерта (UTC).</summary>
    public DateTime? LastAttemptAt { get; set; }

    /// <summary>
    /// Статус последней попытки: <c>pending</c>, <c>played</c>, <c>failed</c>.
    /// </summary>
    public string? LastAttemptStatus { get; set; }

    /// <summary>Причина последнего провала.</summary>
    public string? LastAttemptError { get; set; }

    /// <summary>Корреляция последней попытки для сопоставления с итогом.</summary>
    public Guid? LastAttemptCorrelationId { get; set; }

    /// <summary>Провалов подряд; сбрасывается успешным показом.</summary>
    public int ConsecutiveFailures { get; set; }

    /// <summary>До какого момента новые попытки не начинаются (UTC).</summary>
    public DateTime? CooldownUntil { get; set; }
}
