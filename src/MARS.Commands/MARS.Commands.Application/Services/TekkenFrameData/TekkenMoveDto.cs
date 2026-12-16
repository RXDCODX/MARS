namespace MARS.Commands.Application.Services.TekkenFrameData;

public sealed class TekkenMoveDto
{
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
