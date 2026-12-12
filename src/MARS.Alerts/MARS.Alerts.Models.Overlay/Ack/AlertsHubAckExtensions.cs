using System.Reflection;

namespace MARS.Alerts.Models.Overlay.Ack;

/// <summary>
/// Точка входа механизма подтверждений для оверлейного хаба.
/// </summary>
public static class AlertsHubAckExtensions
{
    /// <summary>
    /// Возвращает клиент хаба, который проставляет корреляцию и ждёт
    /// подтверждения доставки и проигрывания.
    /// </summary>
    /// <example>
    /// <code>
    /// await hub.Clients.All
    ///     .WithAck(new AckPolicy { Pickup = TimeSpan.FromSeconds(30), Playback = ... }, tracker)
    ///     .Alert(new AlertEvent { Media = media });
    /// </code>
    /// </example>
    public static IAlertsHub WithAck(this IAlertsHub clients, AckPolicy policy, IAckTracker tracker)
    {
        ArgumentNullException.ThrowIfNull(clients);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(tracker);

        if (policy.Pickup <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(policy),
                policy.Pickup,
                "Pickup должен быть положительным."
            );
        }

        if (policy.Playback <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(policy),
                policy.Playback,
                "Playback должен быть положительным."
            );
        }

        if (policy.MaxAttempts < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(policy),
                policy.MaxAttempts,
                "MaxAttempts должен быть не меньше 1."
            );
        }

        var proxy = DispatchProxy.Create<IAlertsHub, AckedAlertsHubProxy>();
        ((AckedAlertsHubProxy)proxy).Configure(clients, tracker, policy);

        return proxy;
    }
}
