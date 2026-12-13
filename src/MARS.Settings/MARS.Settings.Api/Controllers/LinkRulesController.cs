using MARS.Settings.Application;
using MARS.Settings.Domain;
using MARS.Settings.Models;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Settings.Api.Controllers;

/// <summary>
/// Панель управления правилами замены ссылок: CRUD и общий выключатель.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Tags("LinkRules")]
public sealed class LinkRulesController(LinkRuleService service) : ControllerBase
{
    /// <summary>
    /// Переменные, которые потребители умеют подставлять в замену. Список живёт
    /// здесь, а не в Application: какие переменные есть у платформы — знание
    /// платформы, а не хранилища правил.
    /// </summary>
    private static readonly string[] KnownVariables = ["user"];

    [HttpGet]
    public async Task<ActionResult<OperationResult<LinkRulesSnapshotDto>>> Get(
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<OperationResult<LinkRulesSnapshotDto>> result;

        var snapshot = await service.GetSnapshotAsync(cancellationToken);
        result = Ok(
            OperationResult<LinkRulesSnapshotDto>.Ok(
                new LinkRulesSnapshotDto(
                    snapshot.MasterEnabled,
                    snapshot.Rules.Select(ToDto).ToList()
                )
            )
        );

        return result;
    }

    [HttpPost]
    public async Task<ActionResult<OperationResult<LinkRuleDto>>> Create(
        [FromBody] LinkRuleSaveRequest? request,
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<OperationResult<LinkRuleDto>> result;

        if (request is null)
        {
            result = Ok(OperationResult<LinkRuleDto>.Fail("Тело запроса пустое."));
        }
        else if (!TryBuildInput(request, out var input, out var error))
        {
            result = Ok(OperationResult<LinkRuleDto>.Fail(error));
        }
        else
        {
            result = await SaveAsync(service.CreateAsync(input, KnownVariables, cancellationToken));
        }

        return result;
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<OperationResult<LinkRuleDto>>> Update(
        Guid id,
        [FromBody] LinkRuleSaveRequest? request,
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<OperationResult<LinkRuleDto>> result;

        if (request is null)
        {
            result = Ok(OperationResult<LinkRuleDto>.Fail("Тело запроса пустое."));
        }
        else if (!TryBuildInput(request, out var input, out var error))
        {
            result = Ok(OperationResult<LinkRuleDto>.Fail(error));
        }
        else
        {
            result = await SaveAsync(
                service.UpdateAsync(id, input, KnownVariables, cancellationToken)
            );
        }

        return result;
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<OperationResult>> Delete(
        Guid id,
        CancellationToken cancellationToken = default
    )
    {
        return Ok(await service.DeleteAsync(id, cancellationToken));
    }

    [HttpPut("master-enabled")]
    public async Task<ActionResult<OperationResult>> SetMasterEnabled(
        [FromBody] SetMasterEnabledRequest? request,
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<OperationResult> result;

        if (request is null)
        {
            result = Ok(OperationResult.Fail("Тело запроса пустое."));
        }
        else
        {
            result = Ok(await service.SetMasterEnabledAsync(request.Enabled, cancellationToken));
        }

        return result;
    }

    [HttpPost("validate")]
    public ActionResult<OperationResult<ValidateRuleResult>> Validate(
        [FromBody] ValidateRuleRequest? request
    )
    {
        ActionResult<OperationResult<ValidateRuleResult>> result;

        if (request is null)
        {
            result = Ok(
                OperationResult<ValidateRuleResult>.Ok(
                    new ValidateRuleResult(false, ["Тело запроса пустое."])
                )
            );
        }
        else
        {
            var validation = service.Validate(request.Pattern, request.Replacement, KnownVariables);
            result = Ok(
                OperationResult<ValidateRuleResult>.Ok(
                    new ValidateRuleResult(validation.IsValid, validation.Errors)
                )
            );
        }

        return result;
    }

    private async Task<ActionResult<OperationResult<LinkRuleDto>>> SaveAsync(
        Task<OperationResult<LinkRule>> operation
    )
    {
        var saved = await operation;

        return saved.Success && saved.Result is not null
            ? Ok(OperationResult<LinkRuleDto>.Ok(ToDto(saved.Result)))
            : Ok(
                OperationResult<LinkRuleDto>.Fail(
                    saved.ErrorMessage ?? "Не удалось сохранить правило."
                )
            );
    }

    private static bool TryBuildInput(
        LinkRuleSaveRequest request,
        out LinkRuleInput input,
        out string error
    )
    {
        input = null!;
        error = string.Empty;

        if (!TryParseName(request.Action, out LinkRuleAction action))
        {
            error = $"Неизвестное действие: «{request.Action}».";
            return false;
        }

        if (!TryParseName(request.ChatScope, out LinkRuleChatScope chatScope))
        {
            error = $"Неизвестная область чатов: «{request.ChatScope}».";
            return false;
        }

        var platforms = default(LinkRulePlatform);
        foreach (var name in request.Platforms ?? [])
        {
            if (!TryParseName(name, out LinkRulePlatform platform))
            {
                error = $"Неизвестная платформа: «{name}».";
                return false;
            }

            platforms |= platform;
        }

        var chats = new List<LinkRuleChatInput>();
        foreach (var chat in request.Chats ?? [])
        {
            if (!TryParseName(chat.Platform, out LinkRulePlatform platform))
            {
                error = $"Неизвестная платформа чата: «{chat.Platform}».";
                return false;
            }

            chats.Add(new LinkRuleChatInput(platform, chat.ExternalId, chat.Title));
        }

        input = new LinkRuleInput(
            request.Name,
            request.Order,
            request.IsEnabled,
            request.Pattern,
            request.Replacement,
            action,
            platforms,
            chatScope,
            request.IgnoreBots,
            chats
        );

        return true;
    }

    /// <summary>
    /// Разбор перечисления по имени. Числовая строка не принимается: клиент
    /// присылает имена, а случайное «1» не должно означать Telegram.
    /// </summary>
    private static bool TryParseName<T>(string? value, out T result)
        where T : struct, Enum
    {
        result = default;

        var name = Enum.GetNames<T>()
            .FirstOrDefault(candidate => string.Equals(candidate, value, StringComparison.Ordinal));

        return name is not null && Enum.TryParse(name, out result);
    }

    private static LinkRuleDto ToDto(LinkRule rule) =>
        new(
            rule.Id,
            rule.Name,
            rule.Order,
            rule.IsEnabled,
            rule.Pattern,
            rule.Replacement,
            rule.Action.ToString(),
            ToPlatformNames(rule.Platforms),
            rule.ChatScope.ToString(),
            rule.IgnoreBots,
            rule.Chats.Select(chat => new LinkRuleChatRefDto(
                    chat.Platform.ToString(),
                    chat.ExternalId,
                    chat.Title
                ))
                .ToList()
        );

    private static List<string> ToPlatformNames(LinkRulePlatform platforms)
    {
        var names = new List<string>(2);

        if ((platforms & LinkRulePlatform.Telegram) != 0)
        {
            names.Add(LinkRulePlatform.Telegram.ToString());
        }

        if ((platforms & LinkRulePlatform.Discord) != 0)
        {
            names.Add(LinkRulePlatform.Discord.ToString());
        }

        return names;
    }
}
