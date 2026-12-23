using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MARS.SoundRequest.Integration.Tests;

/// <summary>
/// Минимальный HTTP-сервер на loopback: отдаёт заранее заданный ответ на
/// метод и путь запроса. Сети нет, порт свободный, тело запроса не читается.
/// </summary>
internal sealed class LoopbackHttpStub : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Func<string, string, Response> _responder;
    private readonly Task _acceptLoop;

    private LoopbackHttpStub(
        TcpListener listener,
        Uri baseAddress,
        Func<string, string, Response> responder
    )
    {
        _listener = listener;
        BaseAddress = baseAddress;
        _responder = responder;
        _acceptLoop = AcceptLoopAsync(_cts.Token);
    }

    public Uri BaseAddress { get; }

    public static LoopbackHttpStub Start(Func<string, string, Response> responder)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        return new LoopbackHttpStub(listener, new Uri($"http://127.0.0.1:{port}"), responder);
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync();
        _listener.Stop();

        try
        {
            await _acceptLoop;
        }
        catch (OperationCanceledException) { }

        _cts.Dispose();
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }

            _ = HandleAsync(client, cancellationToken);
        }
    }

    private async Task HandleAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using (client)
        {
            try
            {
                var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                var requestLine = await reader.ReadLineAsync(cancellationToken);
                if (requestLine is null)
                {
                    return;
                }

                string? header;
                do
                {
                    header = await reader.ReadLineAsync(cancellationToken);
                } while (!string.IsNullOrEmpty(header));

                var parts = requestLine.Split(' ');
                var method = parts[0];
                var path = parts.Length > 1 ? parts[1].Split('?')[0] : "/";
                var response = _responder(method, path);
                var head =
                    $"HTTP/1.1 {response.StatusCode} {response.ReasonPhrase}\r\nContent-Type: {response.ContentType}\r\nContent-Length: {response.Body.Length}\r\nConnection: close\r\n\r\n";

                await stream.WriteAsync(Encoding.ASCII.GetBytes(head), cancellationToken);
                await stream.WriteAsync(response.Body, cancellationToken);
            }
            catch (IOException) { }
            catch (OperationCanceledException) { }
        }
    }

    public sealed record Response(
        int StatusCode,
        string ReasonPhrase,
        string ContentType,
        byte[] Body
    )
    {
        public static Response Json(
            string json,
            int statusCode = 200,
            string reasonPhrase = "OK"
        ) => new(statusCode, reasonPhrase, "application/json", Encoding.UTF8.GetBytes(json));

        public static Response NotFound() => Json("{}", 404, "Not Found");
    }
}
