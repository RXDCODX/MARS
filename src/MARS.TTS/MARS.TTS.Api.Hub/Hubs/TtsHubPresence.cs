using MARS.TTS.Application.Ports;

namespace MARS.TTS.Api.Hub.Hubs;

/// <summary>
/// Счётчик подключений к <see cref="TtsHub"/>. Регистрируется синглтоном:
/// экземпляр хаба создаётся на каждое соединение, а состояние должно быть общим.
/// </summary>
/// <remarks>
/// <see cref="Remove"/> не уходит в минус: SignalR может сообщить об
/// отключении соединения, которое не проходило через <see cref="Add"/>
/// (например, если подключение сорвалось на этапе рукопожатия), и тогда
/// «−1 клиент» навсегда выключил бы синтез.
/// </remarks>
public sealed class TtsHubPresence : ITtsHubPresence
{
    private int _connectedClients;

    public int ConnectedClients => Volatile.Read(ref _connectedClients);

    public void Add() => Interlocked.Increment(ref _connectedClients);

    public void Remove()
    {
        var current = Volatile.Read(ref _connectedClients);
        while (current > 0)
        {
            var observed = Interlocked.CompareExchange(ref _connectedClients, current - 1, current);
            if (observed == current)
            {
                return;
            }

            current = observed;
        }
    }
}
