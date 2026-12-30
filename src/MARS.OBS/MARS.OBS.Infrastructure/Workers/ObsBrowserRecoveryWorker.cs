using System.Net.WebSockets;
using System.Text.Json;
using MARS.OBS.Application.Configuration;
using MARS.OBS.Infrastructure.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.OBS.Infrastructure.Workers;

/// <summary>
/// Находит зависшие page-таргеты OBS (пустой title и about:blank внутри) через
/// CDP и перезагружает соответствующий browser_source через OBS WebSocket, а при
/// отсутствии совпадения делает Page.navigate через CDP.
/// </summary>
public class ObsBrowserRecoveryWorker : BackgroundService
{
    private static readonly TimeSpan CdpTimeout = TimeSpan.FromSeconds(5);

    private readonly IObsWebSocketClient _obsClient;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ObsConfiguration _options;
    private readonly ILogger<ObsBrowserRecoveryWorker> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly Dictionary<string, DateTimeOffset> _attempts = new(StringComparer.Ordinal);

    public ObsBrowserRecoveryWorker(
        IObsWebSocketClient obsClient,
        IHttpClientFactory httpClientFactory,
        IOptions<ObsConfiguration> options,
        ILogger<ObsBrowserRecoveryWorker> logger,
        TimeProvider timeProvider
    )
    {
        _obsClient = obsClient;
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    public async Task RunCycleAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var targets = await GetCdpTargetsAsync(cancellationToken);
        if (targets is null)
        {
            return;
        }

        var candidateUrls = targets
            .Where(IsPotentialStuckTarget)
            .Select(target => target.Url)
            .ToHashSet(StringComparer.Ordinal);

        var stuckTargets = new List<CdpTarget>();
        var now = _timeProvider.GetUtcNow();
        var cooldown = TimeSpan.FromSeconds(Math.Max(0, _options.RetryCooldownSeconds));

        foreach (var target in targets)
        {
            if (!IsPotentialStuckTarget(target))
            {
                continue;
            }

            if (
                _attempts.TryGetValue(target.Url, out var attemptedAt)
                && now - attemptedAt < cooldown
            )
            {
                continue;
            }

            _attempts[target.Url] = now;
            var isBlank = await IsBlankDocumentAsync(target, cancellationToken);
            if (isBlank == true)
            {
                stuckTargets.Add(target);
            }
            else if (isBlank == false)
            {
                _attempts.Remove(target.Url);
            }
        }

        foreach (var url in _attempts.Keys.Where(url => !candidateUrls.Contains(url)).ToArray())
        {
            _attempts.Remove(url);
        }

        if (stuckTargets.Count == 0)
        {
            return;
        }

        var browserInputs = await GetBrowserInputsByUrlAsync(cancellationToken);

        foreach (var target in stuckTargets)
        {
            await RecoverTargetAsync(target, browserInputs, cancellationToken);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(1, _options.ReloadIntervalSeconds));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunCycleAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "OBS browser recovery cycle failed");
            }

            try
            {
                await Task.Delay(interval, _timeProvider, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task<List<CdpTarget>?> GetCdpTargetsAsync(CancellationToken cancellationToken)
    {
        List<CdpTarget>? result = null;
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken
            );
            timeoutCts.CancelAfter(CdpTimeout);
            using var httpClient = _httpClientFactory.CreateClient(
                nameof(ObsBrowserRecoveryWorker)
            );
            var url = $"{_options.CdpBaseUrl.TrimEnd('/')}/json/list";
            using var response = await httpClient.GetAsync(url, timeoutCts.Token);
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadAsStringAsync(timeoutCts.Token);
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind == JsonValueKind.Array)
            {
                result = [];
                foreach (var element in document.RootElement.EnumerateArray())
                {
                    result.Add(
                        new CdpTarget(
                            ReadString(element, "id"),
                            ReadString(element, "type"),
                            ReadString(element, "title"),
                            ReadString(element, "url") ?? string.Empty,
                            ReadString(element, "webSocketDebuggerUrl")
                        )
                    );
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to read OBS CDP target list");
        }

        return result;
    }

    private bool IsPotentialStuckTarget(CdpTarget target) =>
        string.Equals(target.Type, "page", StringComparison.Ordinal)
        && string.IsNullOrWhiteSpace(target.Title)
        && Uri.TryCreate(target.Url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && RewriteCdpWebSocketUri(target.WebSocketDebuggerUrl) is not null;

    private async Task<bool?> IsBlankDocumentAsync(
        CdpTarget target,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var uri = RewriteCdpWebSocketUri(target.WebSocketDebuggerUrl);
            if (uri is null)
            {
                return false;
            }

            using var socket = new ClientWebSocket();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken
            );
            timeoutCts.CancelAfter(CdpTimeout);
            await socket.ConnectAsync(uri, timeoutCts.Token);
            var evaluation = await SendCdpCommandAsync(
                socket,
                "Runtime.evaluate",
                new { expression = "document.location.href", returnByValue = true },
                timeoutCts.Token
            );
            if (
                !evaluation.TryGetProperty("result", out var result)
                || !result.TryGetProperty("value", out var value)
                || value.ValueKind != JsonValueKind.String
            )
            {
                return null;
            }

            var location = value.GetString() ?? string.Empty;
            return string.IsNullOrWhiteSpace(location)
                || location.StartsWith("about:blank", StringComparison.OrdinalIgnoreCase);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Failed to evaluate CDP document location for {Url}",
                target.Url
            );
            return null;
        }
    }

    private async Task<Dictionary<string, List<string>>> GetBrowserInputsByUrlAsync(
        CancellationToken cancellationToken
    )
    {
        var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        try
        {
            if (!_obsClient.IsConnected)
            {
                await _obsClient.ConnectAsync(cancellationToken);
            }

            var inputList = await _obsClient.RequestAsync(
                "GetInputList",
                cancellationToken: cancellationToken
            );
            if (
                inputList.ValueKind != JsonValueKind.Object
                || !inputList.TryGetProperty("inputs", out var inputs)
            )
            {
                return result;
            }

            foreach (var input in inputs.EnumerateArray())
            {
                var inputKind = ReadString(input, "inputKind");
                if (
                    inputKind is null
                    || !inputKind.Contains("browser", StringComparison.OrdinalIgnoreCase)
                )
                {
                    continue;
                }

                var inputName = ReadString(input, "inputName");
                if (string.IsNullOrWhiteSpace(inputName))
                {
                    continue;
                }

                try
                {
                    var settingsData = await _obsClient.RequestAsync(
                        "GetInputSettings",
                        new { inputName },
                        cancellationToken
                    );
                    if (
                        settingsData.ValueKind != JsonValueKind.Object
                        || !settingsData.TryGetProperty("inputSettings", out var settings)
                        || settings.ValueKind != JsonValueKind.Object
                        || !settings.TryGetProperty("url", out var urlElement)
                        || urlElement.GetString() is not { Length: > 0 } url
                    )
                    {
                        continue;
                    }

                    if (!result.TryGetValue(url, out var names))
                    {
                        names = [];
                        result[url] = names;
                    }

                    names.Add(inputName!);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(
                        exception,
                        "Failed to read OBS settings for input {InputName}",
                        inputName
                    );
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to read OBS browser source inputs");
        }

        return result;
    }

    private async Task RecoverTargetAsync(
        CdpTarget target,
        Dictionary<string, List<string>> browserInputs,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var recovered = false;
            if (browserInputs.TryGetValue(target.Url, out var inputNames))
            {
                foreach (var inputName in inputNames)
                {
                    try
                    {
                        await _obsClient.RequestAsync(
                            "PressInputPropertiesButton",
                            new { inputName, propertyName = "refreshnocache" },
                            cancellationToken
                        );
                        recovered = true;
                    }
                    catch (OperationCanceledException)
                        when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        _logger.LogWarning(
                            exception,
                            "Failed to refresh OBS browser source {InputName}",
                            inputName
                        );
                    }
                }

                if (recovered)
                {
                    _logger.LogInformation(
                        "Refreshed stuck OBS browser source(s) for {Url}",
                        target.Url
                    );
                }
            }

            if (!recovered)
            {
                await NavigateCdpAsync(target, cancellationToken);
                _logger.LogInformation(
                    "Recovered stuck OBS page by CDP navigate: {Url}",
                    target.Url
                );
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to recover stuck OBS page {Url}", target.Url);
        }
    }

    private async Task NavigateCdpAsync(CdpTarget target, CancellationToken cancellationToken)
    {
        var uri = RewriteCdpWebSocketUri(target.WebSocketDebuggerUrl);
        if (uri is null)
        {
            throw new InvalidOperationException(
                $"CDP target has no usable webSocketDebuggerUrl: {target.Url}"
            );
        }

        using var socket = new ClientWebSocket();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(CdpTimeout);
        await socket.ConnectAsync(uri, timeoutCts.Token);
        await SendCdpCommandAsync(
            socket,
            "Page.navigate",
            new { url = target.Url },
            timeoutCts.Token
        );
    }

    private async Task<JsonElement> SendCdpCommandAsync(
        WebSocket socket,
        string method,
        object parameters,
        CancellationToken cancellationToken
    )
    {
        const int commandId = 1;
        var payload = new Dictionary<string, object?>
        {
            ["id"] = commandId,
            ["method"] = method,
            ["params"] = parameters,
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload);
        await socket.SendAsync(
            new ArraySegment<byte>(bytes),
            WebSocketMessageType.Text,
            true,
            cancellationToken
        );

        var buffer = new byte[16 * 1024];
        while (true)
        {
            using var stream = new MemoryStream();
            while (true)
            {
                var received = await socket.ReceiveAsync(
                    new ArraySegment<byte>(buffer),
                    cancellationToken
                );
                if (received.MessageType == WebSocketMessageType.Close)
                {
                    throw new WebSocketException("CDP connection closed before response.");
                }

                stream.Write(buffer, 0, received.Count);
                if (received.EndOfMessage)
                {
                    break;
                }
            }

            using var document = JsonDocument.Parse(stream.ToArray());
            var root = document.RootElement;
            if (
                !root.TryGetProperty("id", out var idElement)
                || idElement.ValueKind != JsonValueKind.Number
                || idElement.GetInt32() != commandId
            )
            {
                continue;
            }

            if (root.TryGetProperty("error", out var error))
            {
                var message = ReadString(error, "message") ?? "CDP command failed";
                throw new InvalidOperationException(message);
            }

            return root.TryGetProperty("result", out var result) ? result.Clone() : default;
        }
    }

    private Uri? RewriteCdpWebSocketUri(string? webSocketDebuggerUrl)
    {
        if (
            string.IsNullOrWhiteSpace(webSocketDebuggerUrl)
            || !Uri.TryCreate(webSocketDebuggerUrl, UriKind.Absolute, out var targetUri)
            || !Uri.TryCreate(_options.CdpBaseUrl, UriKind.Absolute, out var baseUri)
        )
        {
            return null;
        }

        var builder = new UriBuilder(targetUri)
        {
            Scheme = baseUri.Scheme == Uri.UriSchemeHttps ? "wss" : "ws",
            Host = baseUri.Host,
            Port = baseUri.Port,
        };
        return builder.Uri;
    }

    private static string? ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var property)
        && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;

    private sealed record CdpTarget(
        string? Id,
        string? Type,
        string? Title,
        string Url,
        string? WebSocketDebuggerUrl
    );
}
