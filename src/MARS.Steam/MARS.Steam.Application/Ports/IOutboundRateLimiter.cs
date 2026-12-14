namespace MARS.Steam.Application.Ports;

/// <summary>
/// Антифлуд: не чаще одного сообщения в окно на конкретный канал назначения.
/// </summary>
public interface IOutboundRateLimiter
{
    /// <summary>
    /// <c>true</c> — окно свободно и попытка засчитана; <c>false</c> — сообщение
    /// отправлять не нужно, следующий тик попробует снова.
    /// </summary>
    bool TryAcquire(string destination, DateTimeOffset now);
}
