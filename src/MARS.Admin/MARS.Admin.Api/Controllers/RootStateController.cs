using MARS.Admin.Api.Contracts;
using MARS.Admin.Application.Services;
using MARS.Admin.Domain.Entities;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Admin;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Contracts.Messaging;
using MARS.Shared.Kernel.Observability;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace MARS.Admin.Api.Controllers;

[ApiController]
[Authorize(Policy = ServiceAuthExtensionsConstants.PolicyName)]
[Route("api/[controller]")]
public class RootStateController(
    IDbContextFactory<AdminDbContext> dbContextFactory,
    IBusinessActivityLogger businessActivity,
    ILogger<RootStateController> logger,
    IMessageBus? messageBus = null
) : ControllerBase
{
    private static readonly HashSet<string> PublicThemeKeys =
    [
        RootStateKeys.SoundRequestLayout,
        RootStateKeys.SoundRequestOverlayVariant,
    ];

    [HttpGet]
    public async Task<ActionResult<AdminOperationResult<List<RootState>>>> GetAllKeys(
        CancellationToken cancellationToken = default
    )
    {
        var result = AdminOperationResult<List<RootState>>.Bad("Ошибка при получении состояния");

        try
        {
            await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                cancellationToken
            );
            var keys = await dbContext.RootState.AsNoTracking().ToListAsync(cancellationToken);
            result = AdminOperationResult<List<RootState>>.Ok("Состояние получено", keys);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Клиент закрыл запрос (перезагрузка оверлея, уход со страницы) — это не ошибка.
            logger.LogDebug("Запрос всех state-переменных отменён клиентом.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при получении всех state-переменных");
            result = AdminOperationResult<List<RootState>>.Bad(
                $"Ошибка при получении состояния: {ex.Message}",
                []
            );
        }

        return Ok(result);
    }

    [HttpGet("{name}")]
    public async Task<ActionResult<AdminOperationResult<RootState?>>> GetKey(
        [FromRoute] string name,
        CancellationToken cancellationToken = default
    )
    {
        var result = AdminOperationResult<RootState?>.Bad("Ошибка при получении переменной");

        if (!string.IsNullOrWhiteSpace(name))
        {
            try
            {
                await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                    cancellationToken
                );
                var state = await dbContext
                    .RootState.AsNoTracking()
                    .SingleOrDefaultAsync(s => s.Name == name, cancellationToken);

                if (state is not null)
                {
                    result = AdminOperationResult<RootState?>.Ok("Переменная найдена", state);
                }
                else
                {
                    result = AdminOperationResult<RootState?>.Bad(
                        $"Переменная с именем '{name}' не найдена",
                        null
                    );
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Клиент закрыл запрос (перезагрузка оверлея, уход со страницы) — это не ошибка.
                logger.LogDebug("Запрос переменной {Name} отменён клиентом.", name);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка при получении переменной {Name}", name);
                result = AdminOperationResult<RootState?>.Bad(
                    $"Ошибка при получении переменной: {ex.Message}",
                    null
                );
            }
        }
        else
        {
            result = AdminOperationResult<RootState?>.Bad(
                "Имя переменной не может быть пустым",
                null
            );
        }

        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<AdminOperationResult<RootState>>> UpsertKey(
        [FromBody] RootState request,
        CancellationToken cancellationToken = default
    )
    {
        var result = AdminOperationResult<RootState>.Bad("Ошибка при сохранении переменной");

        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            try
            {
                await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                    cancellationToken
                );

                var existingState = await dbContext.RootState.SingleOrDefaultAsync(
                    s => s.Name == request.Name,
                    cancellationToken
                );

                if (existingState is not null)
                {
                    existingState.Value = request.Value;
                    existingState.Description = request.Description;
                    existingState.TypeDescription = request.TypeDescription;
                    dbContext.RootState.Update(existingState);
                }
                else
                {
                    await dbContext.RootState.AddAsync(request, cancellationToken);
                }

                await dbContext.SaveChangesAsync(cancellationToken);
                await PublishThemeChangedAsync(
                    request.Name,
                    request.Value ?? string.Empty,
                    existingState is not null ? "updated" : "created"
                );

                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "admin-root-state",
                        Action = "upserted",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "admin",
                        ActorDisplayName = "MARS.Admin",
                        Platform = "Admin",
                        SubjectType = "root-state",
                        SubjectId = request.Name,
                        Summary = existingState is not null
                            ? $"обновлена переменная состояния {request.Name}"
                            : $"создана переменная состояния {request.Name}",
                        Metadata = new Dictionary<string, string?>
                        {
                            ["operation"] = existingState is not null ? "updated" : "created",
                        },
                    }
                );

                result = AdminOperationResult<RootState>.Ok(
                    existingState is not null
                        ? $"Переменная '{request.Name}' обновлена"
                        : $"Переменная '{request.Name}' создана",
                    request
                );
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                logger.LogDebug("Сохранение переменной {Name} отменено клиентом.", request.Name);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка при сохранении переменной {Name}", request.Name);
                result = AdminOperationResult<RootState>.Bad(
                    $"Ошибка при сохранении переменной: {ex.Message}"
                );
            }
        }
        else
        {
            result = AdminOperationResult<RootState>.Bad("Имя переменной не может быть пустым");
        }

        return Ok(result);
    }

    [HttpPatch("{name}/value")]
    public async Task<ActionResult<AdminOperationResult<RootState>>> UpdateValue(
        [FromRoute] string name,
        [FromBody] UpdateValueRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var result = AdminOperationResult<RootState>.Bad("Ошибка при обновлении значения");

        if (!string.IsNullOrWhiteSpace(name))
        {
            try
            {
                await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                    cancellationToken
                );

                var state = await dbContext.RootState.SingleOrDefaultAsync(
                    s => s.Name == name,
                    cancellationToken
                );

                if (state is not null)
                {
                    state.Value = request.Value ?? string.Empty;
                    dbContext.RootState.Update(state);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    await PublishThemeChangedAsync(name, state.Value, "updated");

                    businessActivity.Log(
                        new BusinessActivity
                        {
                            Category = "admin-root-state",
                            Action = "value-updated",
                            Outcome = BusinessActivityOutcome.Succeeded,
                            ActorType = "admin",
                            ActorDisplayName = "MARS.Admin",
                            Platform = "Admin",
                            SubjectType = "root-state",
                            SubjectId = name,
                            Summary = $"обновлено значение переменной состояния {name}",
                        }
                    );

                    result = AdminOperationResult<RootState>.Ok(
                        $"Значение переменной '{name}' обновлено",
                        state
                    );
                }
                else
                {
                    result = AdminOperationResult<RootState>.Bad(
                        $"Переменная с именем '{name}' не найдена"
                    );
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                logger.LogDebug("Обновление значения переменной {Name} отменено клиентом.", name);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка при обновлении значения переменной {Name}", name);
                result = AdminOperationResult<RootState>.Bad(
                    $"Ошибка при обновлении значения: {ex.Message}"
                );
            }
        }
        else
        {
            result = AdminOperationResult<RootState>.Bad("Имя переменной не может быть пустым");
        }

        return Ok(result);
    }

    [HttpDelete("{name}")]
    public async Task<ActionResult<AdminOperationResult>> DeleteKey(
        [FromRoute] string name,
        CancellationToken cancellationToken = default
    )
    {
        var result = AdminOperationResult.Bad("Ошибка при удалении переменной");

        if (!string.IsNullOrWhiteSpace(name))
        {
            try
            {
                await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                    cancellationToken
                );

                var state = await dbContext.RootState.SingleOrDefaultAsync(
                    s => s.Name == name,
                    cancellationToken
                );

                if (state is not null)
                {
                    dbContext.RootState.Remove(state);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    await PublishThemeChangedAsync(name, string.Empty, "deleted");

                    businessActivity.Log(
                        new BusinessActivity
                        {
                            Category = "admin-root-state",
                            Action = "deleted",
                            Outcome = BusinessActivityOutcome.Succeeded,
                            ActorType = "admin",
                            ActorDisplayName = "MARS.Admin",
                            Platform = "Admin",
                            SubjectType = "root-state",
                            SubjectId = name,
                            Summary = $"удалена переменная состояния {name}",
                        }
                    );

                    result = AdminOperationResult.Ok($"Переменная '{name}' удалена");
                }
                else
                {
                    result = AdminOperationResult.Bad($"Переменная с именем '{name}' не найдена");
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                logger.LogDebug("Удаление переменной {Name} отменено клиентом.", name);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка при удалении переменной {Name}", name);
                result = AdminOperationResult.Bad($"Ошибка при удалении переменной: {ex.Message}");
            }
        }
        else
        {
            result = AdminOperationResult.Bad("Имя переменной не может быть пустым");
        }

        return Ok(result);
    }

    private async Task PublishThemeChangedAsync(string name, string value, string changeKind)
    {
        if (messageBus is null || !PublicThemeKeys.Contains(name))
        {
            return;
        }

        try
        {
            await messageBus.PublishAsync(
                new RootStateChangedEvent
                {
                    Name = name,
                    Value = value,
                    ChangeKind = changeKind,
                }
            );
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось опубликовать изменение RootState {Name}", name);
        }
    }
}
