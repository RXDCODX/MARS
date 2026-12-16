namespace MARS.Commands.Domain.Entities;

/// <summary>
/// Удар Tekken 8, нормализованный из ответа Okizeme вместе с вычисленными
/// тегами и стойкой, которые нужны командам fd/ffd.
/// </summary>
public sealed class TekkenMove
{
    public string CharacterSlug { get; set; } = string.Empty;
    public TekkenCharacter? Character { get; set; }
    public string Command { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? HitLevel { get; set; }
    public string? Damage { get; set; }
    public string? StartUpFrame { get; set; }
    public string? BlockFrame { get; set; }
    public string? HitFrame { get; set; }
    public string? CounterHitFrame { get; set; }
    public string? Recovery { get; set; }
    public string? VideoUrl { get; set; }
    public string[]? Notes { get; set; }
    public string? StanceCode { get; set; }
    public string? StanceName { get; set; }
    public bool HeatEngage { get; set; }
    public bool HeatSmash { get; set; }
    public bool PowerCrush { get; set; }
    public bool Throw { get; set; }
    public bool Homing { get; set; }
    public bool Tornado { get; set; }
    public bool HeatBurst { get; set; }
    public bool RequiresHeat { get; set; }
}
