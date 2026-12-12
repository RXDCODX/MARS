using System.Reflection;
using MARS.Shared.Contracts.Alerts;

namespace MARS.Alerts.Models.Overlay.Ack;

/// <summary>
/// Обёртка типизированного клиента <see cref="IAlertsHub"/>, которая перед
/// отправкой проставляет в событии идентификатор корреляции и дедлайн, а после
/// отправки регистрирует ожидание подтверждения.
/// </summary>
/// <remarks>
/// <para>
/// Один перехватчик обслуживает все методы интерфейса, включая добавленные
/// позже: рукописный декоратор пришлось бы расширять на каждый новый метод.
/// </para>
/// <para>
/// Методам без payload (<c>Credits</c>, <c>MichaelJackson</c>, <c>PhonkEdit</c>)
/// положить корреляцию некуда, поэтому <c>WithAck</c> для них бросает
/// <see cref="NotSupportedException"/> — молчаливая отправка без ожидания
/// выглядела бы как работающий ack.
/// </para>
/// </remarks>
public class AckedAlertsHubProxy : DispatchProxy
{
    private IAlertsHub _inner = null!;
    private IAckTracker _tracker = null!;
    private AckPolicy _policy = null!;

    internal void Configure(IAlertsHub inner, IAckTracker tracker, AckPolicy policy)
    {
        _inner = inner;
        _tracker = tracker;
        _policy = policy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod is null)
        {
            throw new ArgumentNullException(nameof(targetMethod));
        }

        if (!typeof(Task).IsAssignableFrom(targetMethod.ReturnType))
        {
            return targetMethod.Invoke(_inner, args);
        }

        var payload = args?.OfType<OverlayEventAbstract>().FirstOrDefault();

        if (payload is null)
        {
            throw new NotSupportedException(
                $"Метод {targetMethod.Name} не принимает событие оверлея: "
                    + "идентификатор корреляции некуда положить."
            );
        }

        var correlationId = _policy.CorrelationId ?? Guid.NewGuid();
        payload.CorrelationId = correlationId;
        payload.AckTimeoutMs = (int)_policy.Playback.TotalMilliseconds;

        var primaryConnections = _tracker.SnapshotPrimaryConnections();
        var registered = _tracker.Register(
            correlationId,
            targetMethod.Name,
            _policy,
            primaryConnections,
            () => SendAsync(targetMethod, args)
        );

        if (!registered)
        {
            return Task.CompletedTask;
        }

        try
        {
            var sent = (Task?)targetMethod.Invoke(_inner, args) ?? Task.CompletedTask;
            return ObserveAsync(sent, correlationId);
        }
        catch
        {
            _tracker.Abort(correlationId, "send-failed");
            throw;
        }
    }

    private Task SendAsync(MethodInfo method, object?[]? args)
    {
        return (Task?)method.Invoke(_inner, args) ?? Task.CompletedTask;
    }

    private async Task ObserveAsync(Task send, Guid correlationId)
    {
        try
        {
            await send.ConfigureAwait(false);
        }
        catch
        {
            _tracker.Abort(correlationId, "send-failed");
            throw;
        }
    }
}
