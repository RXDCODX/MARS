using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using MARS.OBS.Application.Models;
using MARS.OBS.Application.Ports;
using MARS.Shared.Kernel.Observability;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.OBS.Infrastructure.Services;

public class HttpObsService(
    IHttpClientFactory factory,
    IBusinessActivityLogger businessActivity,
    ILogger<HttpObsService> logger,
    IHostEnvironment environment
) : IObsService
{
    private readonly Uri _baseAddress = new(
        environment.IsDevelopment() ? "http://localhost:30691" : "http://localhost:30695"
    );

    public bool IsConnected { get; private set; }
    public bool IsPaused { get; private set; }

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = factory.CreateClient("ObsConnector");
            httpClient.BaseAddress = _baseAddress;
            var response = await httpClient.PostAsync("/api/obs/connect", null, cancellationToken);
            response.EnsureSuccessStatusCode();
            await RefreshStatusAsync(cancellationToken);
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "obs",
                    Action = "connected",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "service",
                    ActorDisplayName = "MARS.OBS",
                    SubjectType = "obs",
                    Summary = "подключился к OBS",
                }
            );
        }
        catch (Exception ex)
        {
            businessActivity.Log(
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
                ex
            );
            throw;
        }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = factory.CreateClient("ObsConnector");
            httpClient.BaseAddress = _baseAddress;
            var response = await httpClient.PostAsync(
                "/api/obs/disconnect",
                null,
                cancellationToken
            );
            response.EnsureSuccessStatusCode();
            await RefreshStatusAsync(cancellationToken);
            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "obs",
                    Action = "disconnected",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "service",
                    ActorDisplayName = "MARS.OBS",
                    SubjectType = "obs",
                    Summary = "отключился от OBS",
                }
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to disconnect from OBS via AudioController");
            businessActivity.Log(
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
                ex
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
            using var httpClient = factory.CreateClient("ObsConnector");
            httpClient.BaseAddress = _baseAddress;
            var url = $"/api/obs/screenshot?sourceName={sourceName ?? string.Empty}";
            var response = await httpClient.PostAsync(url, null, cancellationToken);
            response.EnsureSuccessStatusCode();

            var dto = await response.Content.ReadFromJsonAsync<ScreenshotResponse>(
                cancellationToken: cancellationToken
            );

            var path = dto?.ScreenshotPath ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(path))
            {
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "obs",
                        Action = "screenshot-taken",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "service",
                        ActorDisplayName = "MARS.OBS",
                        SubjectType = "obs",
                        Summary = "сделал скриншот OBS",
                    }
                );
            }

            return path;
        }
        catch (Exception ex)
        {
            businessActivity.Log(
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
                ex
            );
            throw;
        }
    }

    public async Task<ObsPauseResult> FreezeAsync(CancellationToken cancellationToken = default)
    {
        return await PostPauseCommandAsync(
            "/api/obs/freeze",
            "frozen",
            "заморозил кадр OBS",
            cancellationToken
        );
    }

    public async Task<ObsPauseResult> UnfreezeAsync(CancellationToken cancellationToken = default)
    {
        return await PostPauseCommandAsync(
            "/api/obs/unfreeze",
            "unfrozen",
            "снял заморозку кадра OBS",
            cancellationToken
        );
    }

    public async Task<ObsPauseResult> SwitchToPauseSceneAsync(
        CancellationToken cancellationToken = default
    )
    {
        return await PostPauseCommandAsync(
            "/api/obs/pause-scene",
            "pause-scene-shown",
            "показал сцену паузы OBS",
            cancellationToken
        );
    }

    public async Task<ObsPauseResult> SwitchFromPauseSceneAsync(
        CancellationToken cancellationToken = default
    )
    {
        return await PostPauseCommandAsync(
            "/api/obs/unpause-scene",
            "pause-scene-hidden",
            "скрыл сцену паузы OBS",
            cancellationToken
        );
    }

    public async Task<ObsPauseResult> TogglePauseAsync(
        ObsPauseMode mode = ObsPauseMode.FreezeFrame,
        CancellationToken cancellationToken = default
    )
    {
        var url = $"/api/obs/toggle?mode={(int)mode}";
        return await PostPauseCommandAsync(
            url,
            "pause-toggled",
            "переключил паузу OBS",
            cancellationToken
        );
    }

    private async Task<ObsPauseResult> PostPauseCommandAsync(
        string url,
        string action,
        string summary,
        CancellationToken cancellationToken
    )
    {
        try
        {
            using var httpClient = factory.CreateClient("ObsConnector");
            httpClient.BaseAddress = _baseAddress;
            var response = await httpClient.PostAsync(url, null, cancellationToken);

            var dto = await response.Content.ReadFromJsonAsync<PauseResultDto>(
                cancellationToken: cancellationToken
            );

            if (response.IsSuccessStatusCode && dto?.Success == true)
            {
                await RefreshStatusAsync(cancellationToken);
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "obs",
                        Action = action,
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "service",
                        ActorDisplayName = "MARS.OBS",
                        SubjectType = "obs",
                        Summary = summary,
                    }
                );
                return ObsPauseResult.Ok(dto.IsPaused, dto.ScreenshotPath);
            }

            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "obs",
                    Action = action,
                    Outcome = BusinessActivityOutcome.Failed,
                    ActorType = "service",
                    ActorDisplayName = "MARS.OBS",
                    SubjectType = "obs",
                    Level = BusinessActivityLevel.Error,
                    Summary = "команда OBS не выполнена",
                }
            );
            return ObsPauseResult.Fail(dto?.Error ?? "Unknown error");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "OBS command failed: {Url}", url);
            businessActivity.Log(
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
                ex
            );
            return ObsPauseResult.Fail(ex.Message);
        }
    }

    private async Task RefreshStatusAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = factory.CreateClient("ObsConnector");
            httpClient.BaseAddress = _baseAddress;
            var response = await httpClient.GetAsync("/api/obs/status", cancellationToken);
            response.EnsureSuccessStatusCode();

            var status = await response.Content.ReadFromJsonAsync<StatusDto>(
                cancellationToken: cancellationToken
            );

            if (status != null)
            {
                IsConnected = status.IsConnected;
                IsPaused = status.IsPaused;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to refresh OBS status");
        }
    }

    private sealed class StatusDto
    {
        [JsonPropertyName("isConnected")]
        public bool IsConnected { get; set; }

        [JsonPropertyName("isPaused")]
        public bool IsPaused { get; set; }
    }

    private sealed class PauseResultDto
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("isPaused")]
        public bool IsPaused { get; set; }

        [JsonPropertyName("error")]
        public string? Error { get; set; }

        [JsonPropertyName("screenshotPath")]
        public string? ScreenshotPath { get; set; }
    }

    private sealed class ScreenshotResponse
    {
        [JsonPropertyName("screenshotPath")]
        public string? ScreenshotPath { get; set; }
    }
}
