using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MARS.OBS.Application.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.OBS.Infrastructure.Services;

/// <summary>
/// Минимальный клиент OBS WebSocket v5: handshake, аутентификация по challenge
/// и корреляция Request/RequestResponse по requestId.
/// </summary>
public class ObsWebSocketClient : IObsWebSocketClient
{
    private static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);

    private readonly ObsConfiguration _options;
    private readonly ILogger<ObsWebSocketClient> _logger;
    private readonly SemaphoreSlim _connectLock = new(1, 1);
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly ConcurrentDictionary<string, PendingRequest> _pending = new();

    private ClientWebSocket? _socket;
    private CancellationTokenSource? _receiveCts;
    private Task? _receiveTask;
    private volatile bool _isConnected;

    public ObsWebSocketClient(
        IOptions<ObsConfiguration> options,
        ILogger<ObsWebSocketClient> logger
    )
    {
        _options = options.Value;
        _logger = logger;
    }

    public bool IsConnected => _isConnected && _socket?.State == WebSocketState.Open;

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        await _connectLock.WaitAsync(cancellationToken);
        try
        {
            if (IsConnected)
            {
                return;
            }

            await ClearConnectionAsync();

            var socket = new ClientWebSocket();
            try
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken
                );
                timeoutCts.CancelAfter(HandshakeTimeout);

                var uri = new UriBuilder("ws", _options.Host, _options.Port).Uri;
                await socket.ConnectAsync(uri, timeoutCts.Token);

                var hello = await ReceiveDocumentAsync(socket, timeoutCts.Token);
                if (hello is null)
                {
                    throw new WebSocketException("OBS closed the connection during handshake.");
                }

                string? authentication = null;
                using (hello)
                {
                    var root = hello.RootElement;
                    if (root.GetProperty("op").GetInt32() != 0)
                    {
                        throw new InvalidOperationException("OBS did not send Hello.");
                    }

                    var d = root.GetProperty("d");
                    if (
                        d.TryGetProperty("authentication", out var auth)
                        && auth.TryGetProperty("challenge", out var challengeElement)
                        && auth.TryGetProperty("salt", out var saltElement)
                    )
                    {
                        var challenge = challengeElement.GetString() ?? string.Empty;
                        var salt = saltElement.GetString() ?? string.Empty;
                        authentication = ComputeAuthentication(challenge, salt);
                    }
                }

                var identify = new Dictionary<string, object?> { ["rpcVersion"] = 1 };
                if (authentication is not null)
                {
                    identify["authentication"] = authentication;
                }

                await SendJsonAsync(
                    socket,
                    new Dictionary<string, object?> { ["op"] = 1, ["d"] = identify },
                    timeoutCts.Token
                );

                while (true)
                {
                    var response = await ReceiveDocumentAsync(socket, timeoutCts.Token);
                    if (response is null)
                    {
                        throw new WebSocketException(
                            "OBS closed the connection before Identified."
                        );
                    }

                    using (response)
                    {
                        var root = response.RootElement;
                        if (root.GetProperty("op").GetInt32() == 2)
                        {
                            break;
                        }
                    }
                }

                _socket = socket;
                _receiveCts = new CancellationTokenSource();
                _isConnected = true;
                _receiveTask = Task.Run(() => ReceiveLoopAsync(socket, _receiveCts.Token));
                _logger.LogDebug(
                    "Connected to OBS WebSocket at {Host}:{Port}",
                    _options.Host,
                    _options.Port
                );
            }
            catch
            {
                _isConnected = false;
                socket.Dispose();
                throw;
            }
        }
        finally
        {
            _connectLock.Release();
        }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _connectLock.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        try
        {
            _isConnected = false;
            await CloseSocketAsync();
            FailPending(new IOException("Disconnected from OBS."));
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "Error while disconnecting from OBS");
        }
        finally
        {
            _connectLock.Release();
        }
    }

    public async Task<JsonElement> RequestAsync(
        string requestType,
        object? requestData = null,
        CancellationToken cancellationToken = default
    )
    {
        var socket = _socket;
        if (!IsConnected || socket is null)
        {
            throw new InvalidOperationException("OBS WebSocket is not connected.");
        }

        var requestId = Guid.NewGuid().ToString("N");
        var pending = new PendingRequest(
            requestType,
            new TaskCompletionSource<JsonElement>(
                TaskCreationOptions.RunContinuationsAsynchronously
            )
        );
        _pending[requestId] = pending;

        try
        {
            var d = new Dictionary<string, object?>
            {
                ["requestType"] = requestType,
                ["requestId"] = requestId,
            };
            if (requestData is not null)
            {
                d["requestData"] = requestData;
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken
            );
            timeoutCts.CancelAfter(RequestTimeout);

            await SendJsonAsync(
                socket,
                new Dictionary<string, object?> { ["op"] = 6, ["d"] = d },
                timeoutCts.Token
            );

            return await pending.Completion.Task.WaitAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"OBS request {requestType} timed out.");
        }
        finally
        {
            _pending.TryRemove(requestId, out _);
        }
    }

    private string ComputeAuthentication(string challenge, string salt)
    {
        var secret = Convert.ToBase64String(
            SHA256.HashData(Encoding.UTF8.GetBytes(_options.Password + salt))
        );
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(secret + challenge)));
    }

    private async Task ReceiveLoopAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        Exception? failure = null;
        try
        {
            while (
                !cancellationToken.IsCancellationRequested && socket.State == WebSocketState.Open
            )
            {
                var document = await ReceiveDocumentAsync(socket, cancellationToken);
                if (document is null)
                {
                    break;
                }

                using (document)
                {
                    HandleMessage(document.RootElement);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception exception)
        {
            failure = exception;
            _logger.LogDebug(exception, "OBS WebSocket receive loop stopped");
        }
        finally
        {
            _isConnected = false;
            FailPending(failure ?? new IOException("OBS WebSocket connection closed."));
        }
    }

    private void HandleMessage(JsonElement root)
    {
        if (!root.TryGetProperty("op", out var opElement) || opElement.GetInt32() != 7)
        {
            return;
        }

        if (!root.TryGetProperty("d", out var d))
        {
            return;
        }

        var requestId = d.TryGetProperty("requestId", out var idElement)
            ? idElement.GetString()
            : null;
        if (requestId is null || !_pending.TryRemove(requestId, out var pending))
        {
            return;
        }

        if (!d.TryGetProperty("requestStatus", out var status))
        {
            pending.Completion.TrySetException(
                new InvalidOperationException("OBS response has no requestStatus.")
            );
            return;
        }

        var success =
            status.TryGetProperty("result", out var resultElement) && resultElement.GetBoolean();
        if (success)
        {
            var responseData = d.TryGetProperty("responseData", out var data)
                ? data.Clone()
                : default;
            pending.Completion.TrySetResult(responseData);
            return;
        }

        var code = status.TryGetProperty("code", out var codeElement) ? codeElement.GetInt32() : 0;
        var comment = status.TryGetProperty("comment", out var commentElement)
            ? commentElement.GetString()
            : null;
        pending.Completion.TrySetException(
            new InvalidOperationException(
                $"OBS request '{pending.RequestType}' failed (code {code}): {comment}"
            )
        );
    }

    private void FailPending(Exception exception)
    {
        foreach (var pair in _pending)
        {
            if (_pending.TryRemove(pair.Key, out var pending))
            {
                pending.Completion.TrySetException(exception);
            }
        }
    }

    private async Task CloseSocketAsync()
    {
        var cts = Interlocked.Exchange(ref _receiveCts, null);
        if (cts is not null)
        {
            await cts.CancelAsync();
        }

        var task = Interlocked.Exchange(ref _receiveTask, null);
        if (task is not null)
        {
            try
            {
                await task.WaitAsync(TimeSpan.FromSeconds(2));
            }
            catch (Exception exception)
            {
                _logger.LogDebug(exception, "OBS receive task did not stop cleanly");
            }
        }

        var socket = Interlocked.Exchange(ref _socket, null);
        if (socket is not null)
        {
            try
            {
                if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                {
                    using var closeCts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    await socket.CloseOutputAsync(
                        WebSocketCloseStatus.NormalClosure,
                        string.Empty,
                        closeCts.Token
                    );
                }
            }
            catch (Exception exception)
            {
                _logger.LogDebug(exception, "OBS WebSocket close handshake failed");
            }
            finally
            {
                socket.Dispose();
            }
        }

        cts?.Dispose();
    }

    private async Task ClearConnectionAsync()
    {
        _isConnected = false;
        await CloseSocketAsync();
        FailPending(new IOException("OBS connection was replaced."));
    }

    private async Task SendJsonAsync(
        WebSocket socket,
        object payload,
        CancellationToken cancellationToken
    )
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload);
        await _sendLock.WaitAsync(cancellationToken);
        try
        {
            await socket.SendAsync(
                new ArraySegment<byte>(bytes),
                WebSocketMessageType.Text,
                true,
                cancellationToken
            );
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private static async Task<JsonDocument?> ReceiveDocumentAsync(
        WebSocket socket,
        CancellationToken cancellationToken
    )
    {
        var buffer = new byte[16 * 1024];
        using var stream = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                cancellationToken
            );
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }

            stream.Write(buffer, 0, result.Count);
            if (result.EndOfMessage)
            {
                return JsonDocument.Parse(stream.ToArray());
            }
        }
    }

    private sealed record PendingRequest(
        string RequestType,
        TaskCompletionSource<JsonElement> Completion
    );
}
