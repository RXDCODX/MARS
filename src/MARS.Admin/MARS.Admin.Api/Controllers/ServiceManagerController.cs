using MARS.Admin.Api.Contracts;
using MARS.Admin.Application.Services;
using MARS.Admin.Application.Services.Logging;
using MARS.Admin.Application.Services.ServiceManager;
using MARS.Admin.Domain.Entities;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Admin.Api.Controllers;

[ApiController]
[Authorize(Policy = ServiceAuthExtensions.PolicyName)]
[Route("api/[controller]")]
public class ServiceManagerController(
    IServiceManager serviceManager,
    ILogQueryService logQueryService,
    ILogger<ServiceManagerController> logger
) : ControllerBase
{
    [HttpGet("status")]
    public async Task<
        ActionResult<AdminOperationResult<Dictionary<string, ServiceStatus>>>
    > GetServicesStatus()
    {
        ActionResult<AdminOperationResult<Dictionary<string, ServiceStatus>>> result;
        try
        {
            var statuses = await serviceManager.GetServicesStatusAsync();
            result = Ok(
                AdminOperationResult<Dictionary<string, ServiceStatus>>.Ok(
                    "Получены статусы сервисов",
                    statuses
                )
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to get services status");
            result = Ok(
                AdminOperationResult<Dictionary<string, ServiceStatus>>.Bad(
                    "Ошибка при получении статусов сервисов",
                    []
                )
            );
        }

        return result;
    }

    [HttpGet("service/{serviceName}")]
    public async Task<ActionResult<AdminOperationResult<ServiceInfo?>>> GetServiceInfo(
        string serviceName
    )
    {
        ActionResult<AdminOperationResult<ServiceInfo?>> result;
        try
        {
            var serviceInfo = await serviceManager.GetServiceInfoAsync(serviceName);

            if (serviceInfo != null)
            {
                result = Ok(
                    AdminOperationResult<ServiceInfo?>.Ok(
                        "Получена информация о сервисе",
                        serviceInfo
                    )
                );
            }
            else
            {
                result = Ok(
                    AdminOperationResult<ServiceInfo?>.Bad(
                        $"Service '{serviceName}' not found",
                        null
                    )
                );
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to get service info for {ServiceName}", serviceName);
            result = Ok(
                AdminOperationResult<ServiceInfo?>.Bad(
                    "Ошибка при получении информации о сервисе",
                    null
                )
            );
        }

        return result;
    }

    [HttpPost("service/{serviceName}/start")]
    public async Task<ActionResult<AdminOperationResult>> StartService(string serviceName)
    {
        ActionResult<AdminOperationResult> result;
        try
        {
            var success = await serviceManager.StartServiceAsync(serviceName);

            if (success)
            {
                result = Ok(
                    AdminOperationResult.Ok($"Service '{serviceName}' started successfully")
                );
            }
            else
            {
                result = Ok(AdminOperationResult.Bad($"Failed to start service '{serviceName}'"));
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to start service {ServiceName}", serviceName);
            result = Ok(AdminOperationResult.Bad("Ошибка при запуске сервиса"));
        }

        return result;
    }

    [HttpPost("service/{serviceName}/stop")]
    public async Task<ActionResult<AdminOperationResult>> StopService(string serviceName)
    {
        ActionResult<AdminOperationResult> result;
        try
        {
            var success = await serviceManager.StopServiceAsync(serviceName);

            if (success)
            {
                result = Ok(
                    AdminOperationResult.Ok($"Service '{serviceName}' stopped successfully")
                );
            }
            else
            {
                result = Ok(AdminOperationResult.Bad($"Failed to stop service '{serviceName}'"));
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to stop service {ServiceName}", serviceName);
            result = Ok(AdminOperationResult.Bad("Ошибка при остановке сервиса"));
        }

        return result;
    }

    [HttpPost("service/{serviceName}/restart")]
    public async Task<ActionResult<AdminOperationResult>> RestartService(string serviceName)
    {
        ActionResult<AdminOperationResult> result;
        try
        {
            var success = await serviceManager.RestartServiceAsync(serviceName);

            if (success)
            {
                result = Ok(
                    AdminOperationResult.Ok($"Service '{serviceName}' restarted successfully")
                );
            }
            else
            {
                result = Ok(AdminOperationResult.Bad($"Failed to restart service '{serviceName}'"));
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to restart service {ServiceName}", serviceName);
            result = Ok(AdminOperationResult.Bad("Ошибка при перезапуске сервиса"));
        }

        return result;
    }

    [HttpGet("service/{serviceName}/logs")]
    public async Task<ActionResult<AdminOperationResult<IEnumerable<ServiceLog>>>> GetServiceLogs(
        string serviceName,
        [FromQuery] int count = 100,
        [FromQuery] string? level = null,
        [FromQuery] string? search = null,
        [FromQuery] int hours = 24,
        [FromQuery] bool businessOnly = false,
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<AdminOperationResult<IEnumerable<ServiceLog>>> result;
        try
        {
            var logs = await logQueryService.QueryAsync(
                new ServiceLogQuery
                {
                    Service = serviceName,
                    Level = level,
                    Search = search,
                    BusinessOnly = businessOnly,
                    Hours = hours,
                    Limit = count,
                },
                cancellationToken
            );
            result = Ok(
                AdminOperationResult<IEnumerable<ServiceLog>>.Ok("Получены логи сервиса", logs)
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to get logs for service {ServiceName}", serviceName);
            result = Ok(
                AdminOperationResult<IEnumerable<ServiceLog>>.Bad(
                    "Ошибка при получении логов сервиса",
                    []
                )
            );
        }

        return result;
    }

    [HttpPost("service/{serviceName}/active")]
    public async Task<ActionResult<AdminOperationResult>> SetServiceActive(
        string serviceName,
        [FromBody] bool isActive
    )
    {
        ActionResult<AdminOperationResult> result;
        try
        {
            var success = await serviceManager.SetServiceActiveAsync(serviceName, isActive);

            if (success)
            {
                result = Ok(
                    AdminOperationResult.Ok(
                        $"Service '{serviceName}' active state set to {isActive}"
                    )
                );
            }
            else
            {
                result = Ok(
                    AdminOperationResult.Bad($"Failed to set service '{serviceName}' active state")
                );
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to set service {ServiceName} active state", serviceName);
            result = Ok(AdminOperationResult.Bad("Ошибка при изменении активности сервиса"));
        }

        return result;
    }

    [HttpGet("services")]
    public async Task<ActionResult<AdminOperationResult<IEnumerable<ServiceInfo>>>> GetAllServices()
    {
        ActionResult<AdminOperationResult<IEnumerable<ServiceInfo>>> result;
        try
        {
            var services = await serviceManager.GetAllServicesAsync();
            result = Ok(
                AdminOperationResult<IEnumerable<ServiceInfo>>.Ok("Получены все сервисы", services)
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to get all services");
            result = Ok(
                AdminOperationResult<IEnumerable<ServiceInfo>>.Bad(
                    "Ошибка при получении всех сервисов",
                    []
                )
            );
        }

        return result;
    }
}
