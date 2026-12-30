using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MARS.OBS.Tests.Support;

/// <summary>
/// Локальный fake OBS WebSocket v5: держит состояние сцен/источников и
/// записывает все запросы, чтобы проверять протокол без настоящего OBS.
/// </summary>
public sealed class FakeObsServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly ConcurrentBag<WebSocket> _sockets = [];

    private FakeObsServer(
        WebApplication app,
        int port,
        string? password,
        string? salt,
        string? challenge
    )
    {
        _app = app;
        Port = port;
        Password = password;
        Salt = salt;
        Challenge = challenge;
    }

    public int Port { get; }
    public string? Password { get; }
    public string? Salt { get; }
    public string? Challenge { get; }

    public string CurrentProgramScene { get; set; } = "Main";
    public List<string> Scenes { get; } = ["Main"];
    public List<string> SceneItems { get; } = [];
    public Dictionary<string, string> InputKinds { get; } = new();
    public Dictionary<string, JsonObject> InputSettings { get; } = new();

    public HashSet<string> FailRequestTypes { get; } = [];
    public List<ObsRequestRecord> Requests { get; } = [];
    public string? ReceivedAuthentication { get; private set; }
    public int Connections { get; private set; }

    public Exception? ConnectionException { get; private set; }

    public static async Task<FakeObsServer> StartAsync(
        string? password = null,
        string? salt = null,
        string? challenge = null
    )
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = "Development" }
        );
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        var app = builder.Build();
        FakeObsServer? server = null;

        app.UseWebSockets();
        app.Map(
            "/",
            async context =>
            {
                if (!context.WebSockets.IsWebSocketRequest)
                {
                    context.Response.StatusCode = 400;
                    return;
                }

                using var socket = await context.WebSockets.AcceptWebSocketAsync();
                await server!.HandleSocketAsync(socket, context.RequestAborted);
            }
        );

        await app.StartAsync();
        var address = app
            .Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>()
            .Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!
            .Addresses.First();
        var port = new Uri(address).Port;
        server = new FakeObsServer(app, port, password, salt, challenge);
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

    private async Task HandleSocketAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        _sockets.Add(socket);
        Connections++;
        try
        {
            await SendAsync(socket, BuildHello(), cancellationToken);

            var identify = await ReceiveAsync(socket, cancellationToken);
            if (identify is null)
            {
                return;
            }

            using (identify)
            {
                var root = identify.RootElement;
                if (root.GetProperty("op").GetInt32() != 1)
                {
                    return;
                }

                if (root.GetProperty("d").TryGetProperty("authentication", out var auth))
                {
                    ReceivedAuthentication = auth.GetString();
                }

                if (Challenge is not null && ReceivedAuthentication != ExpectedAuthentication())
                {
                    await socket.CloseAsync(
                        WebSocketCloseStatus.PolicyViolation,
                        "authentication failed",
                        cancellationToken
                    );
                    return;
                }
            }

            using (
                var identified = JsonDocument.Parse("""{"op":2,"d":{"negotiatedRpcVersion":1}}""")
            )
            {
                await SendAsync(socket, identified.RootElement, cancellationToken);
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
                    if (root.GetProperty("op").GetInt32() != 6)
                    {
                        continue;
                    }

                    var d = root.GetProperty("d");
                    var requestType = d.GetProperty("requestType").GetString()!;
                    var requestId = d.GetProperty("requestId").GetString()!;
                    JsonElement? requestData = d.TryGetProperty("requestData", out var data)
                        ? data.Clone()
                        : null;

                    Requests.Add(new ObsRequestRecord(requestType, requestData));

                    var response = await HandleRequestAsync(requestType, requestData);
                    response["d"]!["requestId"] = requestId;
                    response["d"]!["requestType"] = requestType;
                    using var responseDocument = JsonDocument.Parse(response.ToJsonString());
                    await SendAsync(socket, responseDocument.RootElement, cancellationToken);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        catch (Exception exception)
        {
            ConnectionException = exception;
        }
    }

    private string ExpectedAuthentication()
    {
        var secret = Convert.ToBase64String(
            SHA256.HashData(Encoding.UTF8.GetBytes((Password ?? "") + Salt))
        );
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(secret + Challenge)));
    }

    private JsonObject BuildHello()
    {
        var d = new JsonObject { ["obsWebSocketVersion"] = "5.5.0", ["rpcVersion"] = 1 };
        if (Challenge is not null)
        {
            d["authentication"] = new JsonObject { ["challenge"] = Challenge, ["salt"] = Salt };
        }

        return new JsonObject { ["op"] = 0, ["d"] = d };
    }

    private async Task<JsonObject> HandleRequestAsync(string requestType, JsonElement? data)
    {
        if (FailRequestTypes.Contains(requestType))
        {
            return Failure(500, $"injected failure: {requestType}");
        }

        var responseData = new JsonObject();
        var failure = (string?)null;

        switch (requestType)
        {
            case "GetCurrentProgramScene":
                responseData["currentProgramSceneName"] = CurrentProgramScene;
                break;
            case "GetSceneList":
                responseData["currentProgramSceneName"] = CurrentProgramScene;
                responseData["scenes"] = new JsonArray(
                    Scenes
                        .Select(name => (JsonNode)new JsonObject { ["sceneName"] = name })
                        .ToArray()
                );
                break;
            case "CreateScene":
                Scenes.Add(data!.Value.GetProperty("sceneName").GetString()!);
                break;
            case "SetCurrentProgramScene":
                var sceneName = data!.Value.GetProperty("sceneName").GetString()!;
                if (!Scenes.Contains(sceneName))
                {
                    failure = $"scene not found: {sceneName}";
                }
                else
                {
                    CurrentProgramScene = sceneName;
                }

                break;
            case "GetInputList":
                responseData["inputs"] = new JsonArray(
                    InputKinds
                        .Select(pair =>
                            (JsonNode)
                                new JsonObject
                                {
                                    ["inputName"] = pair.Key,
                                    ["inputKind"] = pair.Value,
                                }
                        )
                        .ToArray()
                );
                break;
            case "GetInputSettings":
                var settingsInput = data!.Value.GetProperty("inputName").GetString()!;
                if (!InputSettings.TryGetValue(settingsInput, out var settings))
                {
                    failure = $"input not found: {settingsInput}";
                }
                else
                {
                    responseData["inputSettings"] = settings.DeepClone();
                    responseData["inputKind"] = InputKinds[settingsInput];
                }

                break;
            case "CreateInput":
                var inputName = data!.Value.GetProperty("inputName").GetString()!;
                var inputKind = data.Value.GetProperty("inputKind").GetString()!;
                var inputScene = data.Value.GetProperty("sceneName").GetString()!;
                if (!Scenes.Contains(inputScene))
                {
                    failure = $"scene not found: {inputScene}";
                    break;
                }

                InputKinds[inputName] = inputKind;
                InputSettings[inputName] = data.Value.TryGetProperty(
                    "inputSettings",
                    out var initialSettings
                )
                    ? JsonObject.Create(initialSettings) ?? new JsonObject()
                    : new JsonObject();
                if (!SceneItems.Contains(inputName))
                {
                    SceneItems.Add(inputName);
                }

                responseData["inputUuid"] = Guid.NewGuid().ToString();
                break;
            case "SetInputSettings":
                var setInput = data!.Value.GetProperty("inputName").GetString()!;
                if (!InputSettings.ContainsKey(setInput))
                {
                    failure = $"input not found: {setInput}";
                    break;
                }

                InputSettings[setInput] = JsonObject.Create(
                    data.Value.GetProperty("inputSettings")
                )!;
                break;
            case "GetSceneItemList":
                responseData["sceneItems"] = new JsonArray(
                    SceneItems
                        .Select(
                            (name, index) =>
                                (JsonNode)
                                    new JsonObject
                                    {
                                        ["sceneItemId"] = index + 1,
                                        ["sourceName"] = name,
                                        ["sceneItemEnabled"] = true,
                                    }
                        )
                        .ToArray()
                );
                break;
            case "CreateSceneItem":
                var createSource = data!.Value.GetProperty("sourceName").GetString()!;
                if (!SceneItems.Contains(createSource))
                {
                    SceneItems.Add(createSource);
                }

                responseData["sceneItemId"] = SceneItems.IndexOf(createSource) + 1;
                break;
            case "SetSceneItemEnabled":
                break;
            case "SaveSourceScreenshot":
                var path = data!.Value.GetProperty("imageFilePath").GetString()!;
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                await File.WriteAllBytesAsync(
                    path,
                    [0x89, 0x50, 0x4E, 0x47],
                    CancellationToken.None
                );
                break;
            case "PressInputPropertiesButton":
                break;
            default:
                failure = $"unsupported request: {requestType}";
                break;
        }

        return failure is null ? Success(responseData) : Failure(500, failure);
    }

    private static JsonObject Success(JsonObject data) =>
        new()
        {
            ["op"] = 7,
            ["d"] = new JsonObject
            {
                ["requestStatus"] = new JsonObject { ["result"] = true, ["code"] = 100 },
                ["responseData"] = data,
            },
        };

    private static JsonObject Failure(int code, string comment) =>
        new()
        {
            ["op"] = 7,
            ["d"] = new JsonObject
            {
                ["requestStatus"] = new JsonObject
                {
                    ["result"] = false,
                    ["code"] = code,
                    ["comment"] = comment,
                },
            },
        };

    private static async Task SendAsync(
        WebSocket socket,
        JsonElement payload,
        CancellationToken cancellationToken
    )
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload);
        await socket.SendAsync(
            new ArraySegment<byte>(bytes),
            WebSocketMessageType.Text,
            true,
            cancellationToken
        );
    }

    private static async Task SendAsync(
        WebSocket socket,
        JsonObject payload,
        CancellationToken cancellationToken
    ) =>
        await socket.SendAsync(
            new ArraySegment<byte>(Encoding.UTF8.GetBytes(payload.ToJsonString())),
            WebSocketMessageType.Text,
            true,
            cancellationToken
        );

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

public sealed record ObsRequestRecord(string RequestType, JsonElement? Data);
