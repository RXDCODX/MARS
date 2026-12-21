using MARS.Admin.Api.Contracts;
using MARS.Admin.Application.Services;
using MARS.Admin.Infrastructure.Postgres.Data;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Kernel.Observability;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EnvironmentVariableEntity = MARS.Admin.Domain.Entities.EnvironmentVariable;

namespace MARS.Admin.Api.Controllers;

[ApiController]
[Authorize(Policy = ServiceAuthExtensionsConstants.PolicyName)]
[Route("api/[controller]")]
public class EnvironmentVariableController(
    IDbContextFactory<AdminDbContext> dbContextFactory,
    IBusinessActivityLogger businessActivity,
    ILogger<EnvironmentVariableController> logger
) : ControllerBase
{
    [HttpGet]
    public async Task<
        ActionResult<AdminOperationResult<List<EnvironmentVariableEntity>>>
    > GetAllVariables(CancellationToken cancellationToken = default)
    {
        ActionResult<AdminOperationResult<List<EnvironmentVariableEntity>>> result;

        try
        {
            await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                cancellationToken
            );
            var variables = await dbContext
                .EnvironmentVariables.AsNoTracking()
                .ToListAsync(cancellationToken);
            result = Ok(
                AdminOperationResult<List<EnvironmentVariableEntity>>.Ok(
                    "Переменные окружения получены",
                    variables
                )
            );
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при получении переменных окружения");
            result = Ok(
                AdminOperationResult<List<EnvironmentVariableEntity>>.Bad(
                    "Ошибка при получении переменных окружения",
                    []
                )
            );
        }

        return result;
    }

    [HttpGet("{key}")]
    public async Task<ActionResult<AdminOperationResult<EnvironmentVariableEntity?>>> GetVariable(
        [FromRoute] string key,
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<AdminOperationResult<EnvironmentVariableEntity?>> result;

        try
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                result = Ok(
                    AdminOperationResult<EnvironmentVariableEntity?>.Bad(
                        "Ключ переменной окружения не может быть пустым",
                        null
                    )
                );
            }
            else
            {
                await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                    cancellationToken
                );
                var variable = await dbContext
                    .EnvironmentVariables.AsNoTracking()
                    .FirstOrDefaultAsync(entity => entity.Key == key, cancellationToken);

                // Блокер №18: GET не должен менять БД. Раньше отсутствующий ключ
                // молча вставлялся с пустым значением, то есть неаутентифицированный
                // (а после включения [Authorize] — всё равно лишний) GET менял состояние.
                if (variable is not null)
                {
                    result = Ok(
                        AdminOperationResult<EnvironmentVariableEntity?>.Ok(
                            "Переменная окружения найдена",
                            variable
                        )
                    );
                }
                else
                {
                    result = Ok(
                        AdminOperationResult<EnvironmentVariableEntity?>.Bad(
                            "Переменная окружения не найдена",
                            null
                        )
                    );
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при получении переменной окружения: Key={Key}", key);
            result = Ok(
                AdminOperationResult<EnvironmentVariableEntity?>.Bad(
                    "Ошибка при получении переменной окружения",
                    null
                )
            );
        }

        return result;
    }

    [HttpPost]
    public async Task<ActionResult<AdminOperationResult>> SetVariable(
        [FromBody] SetEnvironmentVariableRequest request,
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<AdminOperationResult> result;

        try
        {
            if (string.IsNullOrWhiteSpace(request.Key))
            {
                result = Ok(
                    AdminOperationResult.Bad("Ключ переменной окружения не может быть пустым")
                );
            }
            else
            {
                await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                    cancellationToken
                );

                var key = request.Key;
                var value = request.Value ?? string.Empty;
                var variable = await dbContext.EnvironmentVariables.FirstOrDefaultAsync(
                    e => e.Key == key,
                    cancellationToken
                );

                if (variable is not null)
                {
                    variable.Value = value;
                    variable.Description = request.Description;
                    variable.UpdatedAt = DateTime.Now;
                }
                else
                {
                    variable = new EnvironmentVariableEntity
                    {
                        Key = key,
                        Value = value,
                        Description = request.Description,
                        CreatedAt = DateTime.Now,
                        UpdatedAt = DateTime.Now,
                    };
                    await dbContext.EnvironmentVariables.AddAsync(variable, cancellationToken);
                }

                await dbContext.SaveChangesAsync(cancellationToken);
                Environment.SetEnvironmentVariable(key, value);

                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "admin-env",
                        Action = "variable-set",
                        Outcome = BusinessActivityOutcome.Succeeded,
                        ActorType = "admin",
                        ActorDisplayName = "MARS.Admin",
                        Platform = "Admin",
                        SubjectType = "environment-variable",
                        SubjectId = key,
                        Summary = $"установлена переменная окружения {key}",
                    }
                );

                result = Ok(AdminOperationResult.Ok("Переменная окружения успешно установлена"));
            }
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка при установке переменной окружения: Key={Key}",
                request.Key
            );
            result = Ok(AdminOperationResult.Bad("Ошибка при установке переменной окружения"));
        }

        return result;
    }

    [HttpDelete("{key}")]
    public async Task<ActionResult<AdminOperationResult>> DeleteVariable(
        [FromRoute] string key,
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<AdminOperationResult> result;

        try
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                result = Ok(
                    AdminOperationResult.Bad("Ключ переменной окружения не может быть пустым")
                );
            }
            else
            {
                await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                    cancellationToken
                );
                var variable = await dbContext.EnvironmentVariables.FirstOrDefaultAsync(
                    e => e.Key == key,
                    cancellationToken
                );

                if (variable is null)
                {
                    result = Ok(AdminOperationResult.Bad("Переменная окружения не найдена"));
                }
                else
                {
                    variable.Value = null;
                    variable.UpdatedAt = DateTime.Now;
                    dbContext.EnvironmentVariables.Update(variable);
                    await dbContext.SaveChangesAsync(cancellationToken);

                    Environment.SetEnvironmentVariable(key, null);

                    businessActivity.Log(
                        new BusinessActivity
                        {
                            Category = "admin-env",
                            Action = "variable-deleted",
                            Outcome = BusinessActivityOutcome.Succeeded,
                            ActorType = "admin",
                            ActorDisplayName = "MARS.Admin",
                            Platform = "Admin",
                            SubjectType = "environment-variable",
                            SubjectId = key,
                            Summary = $"удалена переменная окружения {key}",
                        }
                    );

                    result = Ok(AdminOperationResult.Ok("Переменная окружения успешно удалена"));
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при удалении переменной окружения: Key={Key}", key);
            result = Ok(AdminOperationResult.Bad("Ошибка при удалении переменной окружения"));
        }

        return result;
    }

    [HttpPost("reload")]
    public async Task<ActionResult<AdminOperationResult>> ReloadVariables(
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<AdminOperationResult> result;

        try
        {
            await using var dbContext = await dbContextFactory.CreateDbContextAsync(
                cancellationToken
            );
            var variables = await dbContext
                .EnvironmentVariables.AsNoTracking()
                .ToListAsync(cancellationToken);

            foreach (var variable in variables)
            {
                if (!string.IsNullOrWhiteSpace(variable.Key))
                {
                    Environment.SetEnvironmentVariable(variable.Key, variable.Value);
                }
            }

            businessActivity.Log(
                new BusinessActivity
                {
                    Category = "admin-env",
                    Action = "variables-reloaded",
                    Outcome = BusinessActivityOutcome.Succeeded,
                    ActorType = "admin",
                    ActorDisplayName = "MARS.Admin",
                    Platform = "Admin",
                    SubjectType = "environment-variable",
                    Summary = "переменные окружения перезагружены",
                    Metadata = new Dictionary<string, string?>
                    {
                        ["count"] = variables.Count.ToString(
                            System.Globalization.CultureInfo.InvariantCulture
                        ),
                    },
                }
            );

            result = Ok(AdminOperationResult.Ok("Переменные окружения успешно перезагружены"));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при перезагрузке переменных окружения");
            result = Ok(AdminOperationResult.Bad("Ошибка при перезагрузке переменных окружения"));
        }

        return result;
    }
}
