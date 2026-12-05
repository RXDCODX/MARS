using System.ComponentModel.DataAnnotations;

namespace MARS.Telegram.Domain.Entities;

public class TelegramRootState
{
    [Key]
    public required string Name { get; set; }

    public string Value { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string TypeDescription { get; set; } = string.Empty;
}
