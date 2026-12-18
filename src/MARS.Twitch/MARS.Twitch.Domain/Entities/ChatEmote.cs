using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MARS.Twitch.Domain.Entities;

/// <summary>
/// Эмодзи чата провайдера (7TV, BTTV, FFZ, Twitch) с сохранённой картинкой.
/// </summary>
[Table("Emotes")]
public class ChatEmote
{
    [MaxLength(32)]
    public required string Provider { get; set; }

    [MaxLength(16)]
    public required string Scope { get; set; }

    [MaxLength(128)]
    public required string EmoteId { get; set; }

    [MaxLength(128)]
    public required string Name { get; set; }

    public int Flags { get; set; }

    public bool Animated { get; set; }

    public bool ZeroWidth { get; set; }

    public int? Width { get; set; }

    public int? Height { get; set; }

    [MaxLength(64)]
    public required string ContentType { get; set; }

    public required byte[] ImageBytes { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
