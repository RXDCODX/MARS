namespace MARS.Shared.Contracts.Alerts;

/// <summary>
/// Зритель получил VIP на Twitch-канале. Направление: MARS.Alerts → MARS.ClientUi.
/// </summary>
public sealed class VipAlertEvent : OverlayEventAbstract
{
    public string DisplayName { get; set; } = string.Empty;
}
