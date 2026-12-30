using System.Text.Json;
using MARS.OBS.Application.Configuration;
using MARS.OBS.Application.Models;
using MARS.OBS.Application.Ports;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.OBS.Infrastructure.Services;

public class ObsWebSocketService : IObsService
{
    private readonly IObsWebSocketClient _client;
    private readonly IBusinessActivityLogger _businessActivity;
    private readonly ILogger<ObsWebSocketService> _logger;
    private readonly ObsConfiguration _options;
    private readonly SemaphoreSlim _pauseLock = new(1, 1);

    private volatile bool _isPaused;
    private string? _savedProgramScene;
    private string? _lastPauseImagePath;

    public ObsWebSocketService(
        IObsWebSocketClient client,
        IBusinessActivityLogger businessActivity,
        ILogger<ObsWebSocketService> logger,
        IOptions<ObsConfiguration> options
    )
    {
        _client = client;
        _businessActivity = businessActivity;
        _logger = logger;
        _options = options.Value;
    }

    public bool IsConnected => _client.IsConnected;
    public bool IsPaused => _isPaused;

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _client.ConnectAsync(cancellationToken);
            LogActivity("connected", "подключился к OBS", BusinessActivityOutcome.Succeeded);
        }
        catch (Exception exception)
        {
            _businessActivity.Log(
                new BusinessActivity
                {
                    Category = "obs",
                    Action = "connected",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "service",
                    ActorDisplayName = "MARS.OBS",
                    SubjectType = "obs",
                    Level = BusinessActivityLevel.Error,
                    Summary = "не удалось подключиться к OBS",
                },
                exception
            );
            throw;
        }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _client.DisconnectAsync(cancellationToken);
            _isPaused = false;
            _savedProgramScene = null;
            _lastPauseImagePath = null;
            LogActivity("disconnected", "отключился от OBS", BusinessActivityOutcome.Succeeded);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to disconnect from OBS");
            _businessActivity.Log(
                new BusinessActivity
                {
                    Category = "obs",
                    Action = "disconnected",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "service",
                    ActorDisplayName = "MARS.OBS",
                    SubjectType = "obs",
                    Level = BusinessActivityLevel.Error,
                    Summary = "не удалось отключиться от OBS",
                },
                exception
            );
        }
    }

    public async Task<string> ScreenshotAsync(
        string? sourceName = null,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await EnsureConnectedAsync(cancellationToken);
            var source = string.IsNullOrWhiteSpace(sourceName)
                ? await GetCurrentProgramSceneAsync(cancellationToken)
                : sourceName;
            var path = await SaveScreenshotAsync(source, "screenshot", cancellationToken);
            LogActivity(
                "screenshot-taken",
                "сделал скриншот OBS",
                BusinessActivityOutcome.Succeeded
            );
            return path;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to take OBS screenshot");
            _businessActivity.Log(
                new BusinessActivity
                {
                    Category = "obs",
                    Action = "screenshot-taken",
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "service",
                    ActorDisplayName = "MARS.OBS",
                    SubjectType = "obs",
                    Level = BusinessActivityLevel.Error,
                    Summary = "не удалось сделать скриншот OBS",
                },
                exception
            );
            throw;
        }
    }

    public Task<ObsPauseResult> FreezeAsync(CancellationToken cancellationToken = default) =>
        ExecutePauseCommandAsync(
            "frozen",
            "заморозил кадр OBS",
            FreezeCoreAsync,
            cancellationToken
        );

    public Task<ObsPauseResult> UnfreezeAsync(CancellationToken cancellationToken = default) =>
        ExecutePauseCommandAsync(
            "unfrozen",
            "снял заморозку кадра OBS",
            UnfreezeCoreAsync,
            cancellationToken
        );

    public Task<ObsPauseResult> SwitchToPauseSceneAsync(
        CancellationToken cancellationToken = default
    ) =>
        ExecutePauseCommandAsync(
            "pause-scene-shown",
            "показал сцену паузы OBS",
            ShowPauseSceneCoreAsync,
            cancellationToken
        );

    public Task<ObsPauseResult> SwitchFromPauseSceneAsync(
        CancellationToken cancellationToken = default
    ) =>
        ExecutePauseCommandAsync(
            "pause-scene-hidden",
            "скрыл сцену паузы OBS",
            UnfreezeCoreAsync,
            cancellationToken
        );

    public Task<ObsPauseResult> TogglePauseAsync(
        ObsPauseMode mode = ObsPauseMode.FreezeFrame,
        CancellationToken cancellationToken = default
    ) =>
        ExecutePauseCommandAsync(
            "pause-toggled",
            "переключил паузу OBS",
            token =>
                mode == ObsPauseMode.PauseScene
                    ? _isPaused
                        ? UnfreezeCoreAsync(token)
                        : ShowPauseSceneCoreAsync(token)
                    : _isPaused
                        ? UnfreezeCoreAsync(token)
                        : FreezeCoreAsync(token),
            cancellationToken
        );

    private async Task<ObsPauseResult> ExecutePauseCommandAsync(
        string action,
        string successSummary,
        Func<CancellationToken, Task<ObsPauseResult>> command,
        CancellationToken cancellationToken
    )
    {
        await _pauseLock.WaitAsync(cancellationToken);
        try
        {
            var result = await command(cancellationToken);
            if (result.Success)
            {
                LogActivity(action, successSummary, BusinessActivityOutcome.Succeeded);
            }
            else
            {
                LogActivity(
                    action,
                    "команда OBS не выполнена",
                    BusinessActivityOutcome.Failed,
                    BusinessActivityLevel.Error
                );
            }

            return result;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "OBS command failed: {Action}", action);
            _businessActivity.Log(
                new BusinessActivity
                {
                    Category = "obs",
                    Action = action,
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "service",
                    ActorDisplayName = "MARS.OBS",
                    SubjectType = "obs",
                    Level = BusinessActivityLevel.Error,
                    Summary = "команда OBS завершилась ошибкой",
                },
                exception
            );
            return ObsPauseResult.Fail(exception.Message);
        }
        finally
        {
            _pauseLock.Release();
        }
    }

    private async Task<ObsPauseResult> FreezeCoreAsync(CancellationToken cancellationToken)
    {
        if (_isPaused)
        {
            return ObsPauseResult.Ok(true, _lastPauseImagePath);
        }

        await EnsureConnectedAsync(cancellationToken);
        var currentScene = await GetCurrentProgramSceneAsync(cancellationToken);
        var imagePath = await SaveScreenshotAsync(currentScene, "pause", cancellationToken);
        await EnsurePauseSceneAsync(cancellationToken);
        await EnsurePauseImageSourceAsync(imagePath, cancellationToken);
        await _client.RequestAsync(
            "SetCurrentProgramScene",
            new { sceneName = _options.PauseSceneName },
            cancellationToken
        );

        _savedProgramScene = currentScene;
        _lastPauseImagePath = imagePath;
        _isPaused = true;
        return ObsPauseResult.Ok(true, imagePath);
    }

    private async Task<ObsPauseResult> ShowPauseSceneCoreAsync(CancellationToken cancellationToken)
    {
        await EnsureConnectedAsync(cancellationToken);
        await EnsurePauseSceneAsync(cancellationToken);
        var currentScene = await GetCurrentProgramSceneAsync(cancellationToken);
        if (!string.Equals(currentScene, _options.PauseSceneName, StringComparison.Ordinal))
        {
            _savedProgramScene = currentScene;
            await _client.RequestAsync(
                "SetCurrentProgramScene",
                new { sceneName = _options.PauseSceneName },
                cancellationToken
            );
        }

        _isPaused = true;
        return ObsPauseResult.Ok(true);
    }

    private async Task<ObsPauseResult> UnfreezeCoreAsync(CancellationToken cancellationToken)
    {
        if (!_isPaused)
        {
            return ObsPauseResult.Ok(false);
        }

        await EnsureConnectedAsync(cancellationToken);
        var currentScene = await GetCurrentProgramSceneAsync(cancellationToken);
        if (
            string.Equals(currentScene, _options.PauseSceneName, StringComparison.Ordinal)
            && !string.IsNullOrWhiteSpace(_savedProgramScene)
        )
        {
            await _client.RequestAsync(
                "SetCurrentProgramScene",
                new { sceneName = _savedProgramScene },
                cancellationToken
            );
        }

        _isPaused = false;
        _savedProgramScene = null;
        _lastPauseImagePath = null;
        return ObsPauseResult.Ok(false);
    }

    private async Task EnsureConnectedAsync(CancellationToken cancellationToken)
    {
        if (!_client.IsConnected)
        {
            await _client.ConnectAsync(cancellationToken);
        }
    }

    private async Task<string> GetCurrentProgramSceneAsync(CancellationToken cancellationToken)
    {
        var data = await _client.RequestAsync(
            "GetCurrentProgramScene",
            cancellationToken: cancellationToken
        );
        if (
            data.ValueKind == JsonValueKind.Object
            && data.TryGetProperty("currentProgramSceneName", out var name)
            && name.GetString() is { Length: > 0 } sceneName
        )
        {
            return sceneName;
        }

        throw new InvalidOperationException("OBS did not report the current program scene.");
    }

    private async Task EnsurePauseSceneAsync(CancellationToken cancellationToken)
    {
        var data = await _client.RequestAsync("GetSceneList", cancellationToken: cancellationToken);
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty("scenes", out var scenes))
        {
            foreach (var scene in scenes.EnumerateArray())
            {
                if (
                    scene.TryGetProperty("sceneName", out var sceneName)
                    && string.Equals(
                        sceneName.GetString(),
                        _options.PauseSceneName,
                        StringComparison.Ordinal
                    )
                )
                {
                    return;
                }
            }
        }

        await _client.RequestAsync(
            "CreateScene",
            new { sceneName = _options.PauseSceneName },
            cancellationToken
        );
    }

    private async Task EnsurePauseImageSourceAsync(
        string imagePath,
        CancellationToken cancellationToken
    )
    {
        var inputs = await _client.RequestAsync(
            "GetInputList",
            cancellationToken: cancellationToken
        );
        var exists = false;
        if (
            inputs.ValueKind == JsonValueKind.Object
            && inputs.TryGetProperty("inputs", out var inputList)
        )
        {
            foreach (var input in inputList.EnumerateArray())
            {
                if (
                    input.TryGetProperty("inputName", out var inputName)
                    && string.Equals(
                        inputName.GetString(),
                        _options.PauseImageSourceName,
                        StringComparison.Ordinal
                    )
                )
                {
                    exists = true;
                    break;
                }
            }
        }

        if (!exists)
        {
            await _client.RequestAsync(
                "CreateInput",
                new
                {
                    sceneName = _options.PauseSceneName,
                    inputName = _options.PauseImageSourceName,
                    inputKind = "image_source",
                    inputSettings = new Dictionary<string, object?> { ["file"] = imagePath },
                    sceneItemEnabled = true,
                },
                cancellationToken
            );
        }

        await EnsurePauseSourceVisibleAsync(cancellationToken);
        await _client.RequestAsync(
            "SetInputSettings",
            new
            {
                inputName = _options.PauseImageSourceName,
                inputSettings = new Dictionary<string, object?> { ["file"] = imagePath },
                overlay = true,
            },
            cancellationToken
        );
    }

    private async Task EnsurePauseSourceVisibleAsync(CancellationToken cancellationToken)
    {
        var items = await _client.RequestAsync(
            "GetSceneItemList",
            new { sceneName = _options.PauseSceneName },
            cancellationToken
        );
        if (
            items.ValueKind == JsonValueKind.Object
            && items.TryGetProperty("sceneItems", out var list)
        )
        {
            foreach (var item in list.EnumerateArray())
            {
                if (
                    !item.TryGetProperty("sourceName", out var sourceNameElement)
                    || !string.Equals(
                        sourceNameElement.GetString(),
                        _options.PauseImageSourceName,
                        StringComparison.Ordinal
                    )
                )
                {
                    continue;
                }

                var enabled =
                    item.TryGetProperty("sceneItemEnabled", out var enabledElement)
                    && enabledElement.GetBoolean();
                if (!enabled && item.TryGetProperty("sceneItemId", out var itemIdElement))
                {
                    await _client.RequestAsync(
                        "SetSceneItemEnabled",
                        new
                        {
                            sceneName = _options.PauseSceneName,
                            sceneItemId = itemIdElement.GetInt32(),
                            sceneItemEnabled = true,
                        },
                        cancellationToken
                    );
                }

                return;
            }
        }

        await _client.RequestAsync(
            "CreateSceneItem",
            new
            {
                sceneName = _options.PauseSceneName,
                sourceName = _options.PauseImageSourceName,
                sceneItemEnabled = true,
            },
            cancellationToken
        );
    }

    private async Task<string> SaveScreenshotAsync(
        string sourceName,
        string prefix,
        CancellationToken cancellationToken
    )
    {
        var path = BuildImagePath(prefix);
        await _client.RequestAsync(
            "SaveSourceScreenshot",
            new
            {
                sourceName,
                imageFilePath = path,
                imageFormat = "png",
                imageCompressionQuality = _options.ScreenshotQuality,
            },
            cancellationToken
        );
        return path;
    }

    private string BuildImagePath(string prefix)
    {
        var directory = string.IsNullOrWhiteSpace(_options.PauseImageHostDirectory)
            ? Path.Combine(Path.GetTempPath(), "MARS.OBS", ".obs")
            : _options.PauseImageHostDirectory;
        if (Path.IsPathRooted(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var separator = directory.Contains('\\') ? '\\' : '/';
        var trimmed = directory.TrimEnd('\\', '/');
        return $"{trimmed}{separator}{prefix}-{Guid.NewGuid():N}.png";
    }

    private void LogActivity(
        string action,
        string summary,
        BusinessActivityOutcome outcome,
        BusinessActivityLevel level = BusinessActivityLevel.Information
    ) =>
        _businessActivity.Log(
            new BusinessActivity
            {
                Category = "obs",
                Action = action,
                Outcome = outcome,
                ActorType = "service",
                ActorDisplayName = "MARS.OBS",
                SubjectType = "obs",
                Level = level,
                Summary = summary,
            }
        );
}
