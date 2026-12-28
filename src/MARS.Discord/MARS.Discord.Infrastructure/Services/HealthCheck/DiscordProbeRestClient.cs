using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using MARS.Discord.Application.Configuration;
using MARS.Discord.Application.Models;
using MARS.Discord.Application.Ports;
using Microsoft.Extensions.Options;
using static MARS.Shared.Constants.Discord.DiscordHealthProbeConstants;

namespace MARS.Discord.Infrastructure.Services.HealthCheck;

/// <summary>
/// REST-клиент Discord API v10 для технической пробы: отправка и удаление
/// сообщения независимо от gateway-клиента. Ошибки классифицируются, а наружу
/// уходят только безопасные описания без токена и URL.
/// </summary>
internal sealed class DiscordProbeRestClient(
    HttpClient httpClient,
    IOptions<DiscordConfiguration> configuration
) : IDiscordProbeRestClient
{
    private static readonly Uri DefaultBaseAddress = new(DiscordApiBaseUrl);
    private readonly Uri _baseAddress = EnsureTrailingSlash(
        httpClient.BaseAddress ?? DefaultBaseAddress
    );
    private readonly string _token = configuration.Value.Token;

    public async Task<DiscordProbeSendResult> SendMessageAsync(
        ulong channelId,
        string content,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(_token))
        {
            return DiscordProbeSendResult.Fail(
                DiscordRestErrorKind.Unauthorized,
                "Токен Discord не задан"
            );
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri(_baseAddress, $"channels/{channelId}/messages")
        )
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { content }),
                Encoding.UTF8,
                "application/json"
            ),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bot", _token);

        var response = await SendSafeAsync(request, cancellationToken);
        if (response.Exception is { } exception)
        {
            response.Response?.Dispose();
            return HandleTransportFailure<DiscordProbeSendResult>(exception);
        }

        using var httpResponse = response.Response!;
        if (!httpResponse.IsSuccessStatusCode)
        {
            var error = DescribeHttpError(httpResponse.StatusCode);
            var kind = Classify(httpResponse.StatusCode);
            return DiscordProbeSendResult.Fail(kind, error);
        }

        try
        {
            await using var stream = await httpResponse.Content.ReadAsStreamAsync(
                cancellationToken
            );
            using var document = await JsonDocument.ParseAsync(
                stream,
                cancellationToken: cancellationToken
            );
            if (
                document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("id", out var idElement)
                && idElement.ValueKind == JsonValueKind.String
                && ulong.TryParse(idElement.GetString(), out var messageId)
                && messageId != 0
            )
            {
                return DiscordProbeSendResult.Ok(messageId);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Тело ответа Discord не разбирается: безопаснее вернуть ошибку без деталей.
        }

        return DiscordProbeSendResult.Fail(
            DiscordRestErrorKind.Unknown,
            "Discord API вернул ответ без идентификатора сообщения"
        );
    }

    public async Task<DiscordProbeDeleteResult> DeleteMessageAsync(
        ulong channelId,
        ulong messageId,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(_token))
        {
            return DiscordProbeDeleteResult.Fail(
                DiscordRestErrorKind.Unauthorized,
                "Токен Discord не задан"
            );
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Delete,
            new Uri(_baseAddress, $"channels/{channelId}/messages/{messageId}")
        );
        request.Headers.Authorization = new AuthenticationHeaderValue("Bot", _token);

        var response = await SendSafeAsync(request, cancellationToken);
        if (response.Exception is { } exception)
        {
            response.Response?.Dispose();
            return HandleTransportFailure<DiscordProbeDeleteResult>(exception);
        }

        using var httpResponse = response.Response!;
        if (httpResponse.IsSuccessStatusCode)
        {
            return DiscordProbeDeleteResult.Ok();
        }

        return DiscordProbeDeleteResult.Fail(
            Classify(httpResponse.StatusCode),
            DescribeHttpError(httpResponse.StatusCode)
        );
    }

    private async Task<SendOutcome> SendSafeAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(RestTimeoutSeconds));

        try
        {
            var response = await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                timeout.Token
            );
            return new SendOutcome(response, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return new SendOutcome(null, exception);
        }
    }

    private static T HandleTransportFailure<T>(Exception exception)
    {
        if (exception is OperationCanceledException)
        {
            return CreateFailure<T>(
                DiscordRestErrorKind.Network,
                "превышено время ожидания ответа Discord API"
            );
        }

        return CreateFailure<T>(
            DiscordRestErrorKind.Network,
            exception is HttpRequestException
                ? "сетевая ошибка при обращении к Discord API"
                : "ошибка при обращении к Discord API"
        );
    }

    private static T CreateFailure<T>(DiscordRestErrorKind kind, string error)
    {
        if (typeof(T) == typeof(DiscordProbeSendResult))
        {
            return (T)(object)DiscordProbeSendResult.Fail(kind, error);
        }

        return (T)(object)DiscordProbeDeleteResult.Fail(kind, error);
    }

    private static DiscordRestErrorKind Classify(HttpStatusCode statusCode) =>
        statusCode switch
        {
            HttpStatusCode.Unauthorized => DiscordRestErrorKind.Unauthorized,
            HttpStatusCode.Forbidden or HttpStatusCode.NotFound =>
                DiscordRestErrorKind.ChannelAccessDenied,
            _ when (int)statusCode >= 500 => DiscordRestErrorKind.ServerError,
            _ => DiscordRestErrorKind.Unknown,
        };

    private static string DescribeHttpError(HttpStatusCode statusCode) =>
        statusCode switch
        {
            HttpStatusCode.Unauthorized => "Discord отклонил токен бота (401 Unauthorized)",
            HttpStatusCode.Forbidden => "У бота нет прав на техканал (403 Forbidden)",
            HttpStatusCode.NotFound => "Техканал не найден (404 Not Found)",
            _ when (int)statusCode >= 500 =>
                $"Discord API вернул ошибку сервера ({(int)statusCode})",
            _ => $"Discord API вернул ошибку ({(int)statusCode})",
        };

    private static Uri EnsureTrailingSlash(Uri uri)
    {
        var text = uri.ToString();
        return text.EndsWith('/') ? uri : new Uri(text + "/");
    }

    private sealed record SendOutcome(HttpResponseMessage? Response, Exception? Exception);
}
