using DSharpPlus;
using MARS.Discord.Infrastructure.Services.Gateway;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// Управляемый клиент gateway без сети: супервизор видит только реальные
/// сигналы DSharpPlus (AllShardsConnected, латентность, счётчик событий), а
/// подключение, переподключение и REST-проверка токена задаются тестом.
/// </summary>
internal sealed class FakeDiscordGatewayClient : IDiscordGatewayClient
{
    private int _connectCalls;
    private int _reconnectCalls;
    private int _disconnectCalls;
    private int _disposeCalls;
    private int _verifyTokenCalls;

    public DiscordClient? Client => null;

    public bool IsSessionConnected { get; set; }

    public int? LatencyMs { get; set; }

    public long EventsReceived { get; set; }

    public bool Disposed { get; private set; }

    public int ConnectCalls => Volatile.Read(ref _connectCalls);

    public int ReconnectCalls => Volatile.Read(ref _reconnectCalls);

    public int DisconnectCalls => Volatile.Read(ref _disconnectCalls);

    public int DisposeCalls => Volatile.Read(ref _disposeCalls);

    public int VerifyTokenCalls => Volatile.Read(ref _verifyTokenCalls);

    public Func<FakeDiscordGatewayClient, Task> ConnectHandler { get; set; } = DefaultConnect;

    public Func<FakeDiscordGatewayClient, Task> ReconnectHandler { get; set; } = DefaultReconnect;

    public Func<
        FakeDiscordGatewayClient,
        CancellationToken,
        Task
    > VerifyTokenHandler { get; set; } = (_, _) => Task.CompletedTask;

    public Func<FakeDiscordGatewayClient, Task> DisconnectHandler { get; set; } =
        _ => Task.CompletedTask;

    public Task ConnectAsync()
    {
        Interlocked.Increment(ref _connectCalls);
        return ConnectHandler(this);
    }

    public Task ReconnectAsync()
    {
        Interlocked.Increment(ref _reconnectCalls);
        return ReconnectHandler(this);
    }

    public Task DisconnectAsync()
    {
        Interlocked.Increment(ref _disconnectCalls);
        return DisconnectHandler(this);
    }

    public Task VerifyTokenAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _verifyTokenCalls);
        return VerifyTokenHandler(this, cancellationToken);
    }

    public int? ReadLatencyMs() => LatencyMs;

    public long ReadReceivedFrames() => EventsReceived;

    public void Dispose()
    {
        Interlocked.Increment(ref _disposeCalls);
        Disposed = true;
        IsSessionConnected = false;
    }

    public static Task DefaultConnect(FakeDiscordGatewayClient client)
    {
        client.IsSessionConnected = true;
        client.LatencyMs = 25;
        client.EventsReceived++;
        return Task.CompletedTask;
    }

    public static Task DefaultReconnect(FakeDiscordGatewayClient client)
    {
        client.IsSessionConnected = true;
        client.LatencyMs = 25;
        client.EventsReceived++;
        return Task.CompletedTask;
    }
}
