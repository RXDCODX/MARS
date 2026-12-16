namespace MARS.Commands.Application.Services.TekkenFrameData;

/// <summary>
/// Сырой удар из JSON Okizeme. Поля остаются строками: источник отдаёт
/// диапазоны и списки через запятую, которые нельзя потерять приведением к числу.
/// </summary>
public sealed class TekkenFrameSourceMove
{
    public string? Name { get; set; }
    public string? Command { get; set; }
    public string? HitLevel { get; set; }
    public string? Damage { get; set; }
    public string? Startup { get; set; }
    public string? Block { get; set; }
    public string? Hit { get; set; }
    public string? Counter { get; set; }
    public string? Recovery { get; set; }
    public string? Notes { get; set; }
    public string? Tags { get; set; }
    public string? Transitions { get; set; }
}
