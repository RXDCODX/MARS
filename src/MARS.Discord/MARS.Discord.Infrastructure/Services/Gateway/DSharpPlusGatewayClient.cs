using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using DSharpPlus;

namespace MARS.Discord.Infrastructure.Services.Gateway;

/// <summary>
/// Продакшен-адаптер DSharpPlus для супервизора gateway. REST-проверка токена
/// идёт точным запросом <c>GET /users/@me</c> с bot-авторизацией.
/// </summary>
[ExcludeFromCodeCoverage]
internal sealed class DSharpPlusGatewayClient(
    DiscordClient client,
    string token,
    HttpClient? httpClient = null
) : IDiscordGatewayClient
{
    private const string UsersMeUrl = "https://discord.com/api/v10/users/@me";

    private static readonly HttpClient SharedHttpClient = new()
    {
        Timeout = Timeout.InfiniteTimeSpan,
    };

    private readonly HttpClient _httpClient = httpClient ?? SharedHttpClient;

    public DiscordClient Client => client;

    public bool IsSessionConnected => client.AllShardsConnected;

    public int? ReadLatencyMs()
    {
        try
        {
            var latency = client.GetConnectionLatency(0);
            return latency > TimeSpan.Zero ? (int)Math.Round(latency.TotalMilliseconds) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public long ReadReceivedFrames()
    {
        try
        {
            return (long)client.GetGatewayMetrics().EventsReceived;
        }
        catch (Exception)
        {
            return -1;
        }
    }

    public Task ConnectAsync() => client.ConnectAsync();

    public Task ReconnectAsync() => client.ReconnectAsync();

    public Task DisconnectAsync() => client.DisconnectAsync();

    public void Dispose() => client.Dispose();

    public Task VerifyTokenAsync(CancellationToken cancellationToken) =>
        VerifyTokenWithHttpAsync(_httpClient, token, cancellationToken);

    internal static async Task VerifyTokenWithHttpAsync(
        HttpClient httpClient,
        string token,
        CancellationToken cancellationToken
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, UsersMeUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bot", token);

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken
        );
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var statusCode = response.StatusCode;
        var message =
            statusCode == HttpStatusCode.Unauthorized
                ? "Discord отклонил токен REST-проверки (401 Unauthorized)"
                : $"Discord REST-проверка токена вернула {(int)statusCode}";
        throw new HttpRequestException(message, inner: null, statusCode: statusCode);
    }
}
