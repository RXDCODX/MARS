using System.ComponentModel.DataAnnotations;
using static MARS.Shared.Constants.Telegram.WTelegramSessionConstants;

namespace MARS.Telegram.Domain.Entities;

public class WTelegramSession
{
    [Key]
    public string Name { get; set; } = DefaultSessionName;

    public byte[] Data { get; set; } = [];
}
