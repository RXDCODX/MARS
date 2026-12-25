using DSharpPlus;

namespace MARS.Discord.Infrastructure.Services.Gateway;

/// <summary>
/// Минимальный контракт клиента gateway, который нужен супервизору:
/// подключение, проверка живости и REST-проверка токена. Позволяет проверить
/// цикл супервизора без сети к Discord.
/// </summary>
internal interface IDiscordGatewayClient : IDisposable
{
    DiscordClient? Client { get; }

    bool IsSessionConnected { get; }

    int? ReadLatencyMs();

    long ReadReceivedFrames();

    Task ConnectAsync();

    Task ReconnectAsync();

    Task DisconnectAsync();

    Task VerifyTokenAsync(CancellationToken cancellationToken);
}
