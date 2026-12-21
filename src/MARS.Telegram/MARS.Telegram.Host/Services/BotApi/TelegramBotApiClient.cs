using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MARS.Telegram.Application.Configuration;
using MARS.Telegram.Infrastructure.MTProto.Messaging;
using Microsoft.Extensions.Options;

namespace MARS.Telegram.Host.Services.BotApi;

/// <summary>
/// Клиент Bot API, которым публикуется меню команд бота.
/// </summary>
/// <remarks>
/// <para>
/// Меню меняет только Bot API: MTProto-метод <c>bots.setBotCommands</c> делал то
/// же самое изнутри сессии WTelegram, но параметры запроса там задавал клиент
/// библиотеки, а ошибка терялась в общем журнале — меню так и не появлялось.
/// Bot API принимает тот же список команд обычным HTTPS-запросом и отвечает
/// причиной отказа, поэтому ошибка видна сразу, а не теряется в журнале.
/// </para>
/// <para>
/// Токен стоит в адресе запроса и является секретом: в журнал попадают только
/// результат вызова и код ответа, сам адрес не логируется.
/// </para>
/// </remarks>
public sealed class TelegramBotApiClient(
    IHttpClientFactory httpClientFactory,
    IOptions<TelegramConfiguration> configuration
)
{
    /// <summary>Имя HTTP-клиента, у которого настроен прокси Bot API.</summary>
    private const string HttpClientName = "TelegramBotApi";

    private const string DefaultBaseUrl = "https://api.telegram.org";

    /// <summary>
    /// Заменяет меню команд бота целиком: Telegram хранит список на своей стороне,
    /// поэтому повторный вызов с тем же набором ничего не ломает.
    /// </summary>
    public async Task<TelegramBotApiResult> SetMyCommandsAsync(
        IReadOnlyList<TelegramBotCommand> commands,
        CancellationToken cancellationToken
    )
    {
        var token = (configuration.Value.BotToken ?? string.Empty).Trim();

        if (token.Length == 0)
        {
            return TelegramBotApiResult.Failure(
                "Токен бота не задан (Telegram__BotToken), публиковать меню нечем."
            );
        }

        var baseUrl = configuration.Value.BotApiBaseUrl;

        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            baseUrl = DefaultBaseUrl;
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{baseUrl.TrimEnd('/')}/bot{token}/setMyCommands"
        )
        {
            Content = JsonContent.Create(new SetMyCommandsRequest { Commands = [.. commands] }),
        };

        var client = httpClientFactory.CreateClient(HttpClientName);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var payload = await response.Content.ReadAsStringAsync(cancellationToken);

            return Parse(response, payload);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException exception)
        {
            return TelegramBotApiResult.Failure($"Bot API недоступен: {exception.Message}");
        }
    }

    /// <summary>
    /// Разбирает ответ Bot API. Прокси может вернуть HTML-страницу вместо JSON,
    /// поэтому тело разбирается только если похоже на ответ Telegram, а иначе
    /// остаётся код ответа.
    /// </summary>
    private static TelegramBotApiResult Parse(HttpResponseMessage response, string payload)
    {
        TelegramBotApiResponse? body = null;

        try
        {
            body = JsonSerializer.Deserialize<TelegramBotApiResponse>(payload);
        }
        catch (JsonException)
        {
            // Не JSON: причину назовёт HTTP-код и начало тела.
        }

        if (body is { Ok: true })
        {
            return TelegramBotApiResult.Success();
        }

        if (!string.IsNullOrWhiteSpace(body?.Description))
        {
            return TelegramBotApiResult.Failure(body.Description);
        }

        return TelegramBotApiResult.Failure(
            $"Bot API ответил HTTP {(int)response.StatusCode} {response.ReasonPhrase}: {Snip(payload)}"
        );
    }

    private static string Snip(string payload)
    {
        var trimmed = payload.Trim();

        return trimmed.Length <= 200 ? trimmed : trimmed[..200] + "…";
    }

    private sealed class SetMyCommandsRequest
    {
        [JsonPropertyName("commands")]
        public TelegramBotCommand[] Commands { get; init; } = [];
    }

    private sealed class TelegramBotApiResponse
    {
        [JsonPropertyName("ok")]
        public bool Ok { get; init; }

        [JsonPropertyName("description")]
        public string? Description { get; init; }
    }
}
