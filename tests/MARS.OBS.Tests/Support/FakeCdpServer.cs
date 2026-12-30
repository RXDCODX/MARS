using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MARS.OBS.Tests.Support;

public sealed class FakeCdpServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly List<FakeCdpTarget> _targets = [];
    private readonly List<string> _navigatedUrls = [];
    private readonly List<string> _evaluatedTargets = [];
    private readonly ConcurrentBag<WebSocket> _sockets = [];

    private FakeCdpServer(WebApplication app, int port)
    {
        _app = app;
        Port = port;
    }

    public int Port { get; }
    public string BaseUrl => $"http://127.0.0.1:{Port}";
    public IReadOnlyList<string> NavigatedUrls => _navigatedUrls;
    public IReadOnlyList<string> EvaluatedTargets => _evaluatedTargets;
    public int ListRequests { get; private set; }
    public bool FailListRequests { get; set; }

    public FakeCdpTarget AddTarget(
        string id,
        string type,
        string title,
        string url,
        string documentLocation
    )
    {
        var target = new FakeCdpTarget(id, type, title, url, documentLocation);
        _targets.Add(target);
        return target;
    }

    public static async Task<FakeCdpServer> StartAsync()
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = "Development" }
        );
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        FakeCdpServer? server = null;

        app.UseWebSockets();
        app.MapGet(
            "/json/list",
            async (HttpContext context) =>
            {
                if (server!.FailListRequests)
                {
                    context.Response.StatusCode = 503;
                    return;
                }

                server.ListRequests++;
                var payload = new JsonArray(
                    server
                        ._targets.Select(target =>
                            (JsonNode)
                                new JsonObject
                                {
                                    ["id"] = target.Id,
                                    ["type"] = target.Type,
                                    ["title"] = target.Title,
                                    ["url"] = target.Url,
                                    // OBS отдаёт localhost/чужой порт: воркер обязан
                                    // подставить host/port из CdpBaseUrl.
                                    ["webSocketDebuggerUrl"] =
                                        $"ws://obs-cdp.invalid:12345/devtools/page/{target.Id}",
                                }
                        )
                        .ToArray()
                );
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(payload.ToJsonString());
            }
        );
        app.Map(
            "/devtools/page/{id}",
            async (HttpContext context, string id) =>
            {
                if (!context.WebSockets.IsWebSocketRequest)
                {
                    context.Response.StatusCode = 400;
                    return;
                }

                using var socket = await context.WebSockets.AcceptWebSocketAsync();
                await server!.HandleCdpSocketAsync(socket, id, context.RequestAborted);
            }
        );

        await app.StartAsync();
        var address = app
            .Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>()
            .Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!
            .Addresses.First();
        server = new FakeCdpServer(app, new Uri(address).Port);
        return server;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var socket in _sockets)
        {
            try
            {
                socket.Abort();
            }
            catch (Exception) { }
        }

        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private async Task HandleCdpSocketAsync(
        WebSocket socket,
        string targetId,
        CancellationToken cancellationToken
    )
    {
        _sockets.Add(socket);
        var target = _targets.FirstOrDefault(item => item.Id == targetId);
        if (target is null)
        {
            await socket.CloseAsync(
                WebSocketCloseStatus.NormalClosure,
                "target not found",
                cancellationToken
            );
            return;
        }

        while (socket.State == WebSocketState.Open)
        {
            var message = await ReceiveAsync(socket, cancellationToken);
            if (message is null)
            {
                return;
            }

            using (message)
            {
                var root = message.RootElement;
                var id = root.GetProperty("id").GetInt32();
                var method = root.GetProperty("method").GetString()!;
                JsonObject response;

                switch (method)
                {
                    case "Runtime.evaluate":
                        _evaluatedTargets.Add(targetId);
                        response = new JsonObject
                        {
                            ["id"] = id,
                            ["result"] = new JsonObject
                            {
                                ["result"] = new JsonObject
                                {
                                    ["type"] = "string",
                                    ["value"] = target.DocumentLocation,
                                },
                            },
                        };
                        break;
                    case "Page.navigate":
                        var url = root.GetProperty("params").GetProperty("url").GetString()!;
                        _navigatedUrls.Add(url);
                        response = new JsonObject
                        {
                            ["id"] = id,
                            ["result"] = new JsonObject { ["frameId"] = "frame-1" },
                        };
                        break;
                    default:
                        response = new JsonObject
                        {
                            ["id"] = id,
                            ["error"] = new JsonObject
                            {
                                ["code"] = -32601,
                                ["message"] = $"method not found: {method}",
                            },
                        };
                        break;
                }

                await socket.SendAsync(
                    new ArraySegment<byte>(Encoding.UTF8.GetBytes(response.ToJsonString())),
                    WebSocketMessageType.Text,
                    true,
                    cancellationToken
                );
            }
        }
    }

    private static async Task<JsonDocument?> ReceiveAsync(
        WebSocket socket,
        CancellationToken cancellationToken
    )
    {
        var buffer = new byte[64 * 1024];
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
}

public sealed class FakeCdpTarget(
    string id,
    string type,
    string title,
    string url,
    string documentLocation
)
{
    public string Id { get; } = id;
    public string Type { get; set; } = type;
    public string Title { get; set; } = title;
    public string Url { get; set; } = url;
    public string DocumentLocation { get; set; } = documentLocation;
}
