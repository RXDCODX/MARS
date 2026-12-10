namespace MARS.Shared.Contracts.Messaging;

/// <summary>
/// Откуда пришёл алерт PyroAlerts.
/// </summary>
public enum PyroAlertSource
{
    /// <summary>Медиа отправлено в секретный донатный чат.</summary>
    Chat,

    /// <summary>Медиа отправлено боту в личку участником чата.</summary>
    DirectMessage,
}
