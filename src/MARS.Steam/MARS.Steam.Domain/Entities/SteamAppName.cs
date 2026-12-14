namespace MARS.Steam.Domain.Entities;

/// <summary>
/// Кэш «appid → имя игры» из публичного справочника Steam.
/// </summary>
/// <remarks>
/// Кэш в базе, а не только в памяти: имя игры не меняется, а справочник
/// отвечает медленно и не всегда. Пустое имя не кэшируется — иначе одна
/// неудачная попытка навсегда оставила бы в сообщениях голый appid.
/// </remarks>
public class SteamAppName
{
    public int AppId { get; set; }

    public string Name { get; set; } = string.Empty;

    public DateTime ResolvedAtUtc { get; set; }
}
