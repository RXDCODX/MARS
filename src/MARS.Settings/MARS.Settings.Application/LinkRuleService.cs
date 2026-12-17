using MARS.Settings.Domain;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using MARS.Shared.Kernel.Text;

namespace MARS.Settings.Application;

/// <summary>
/// Сценарии панели: CRUD правил и общий выключатель.
/// </summary>
/// <remarks>
/// Правило проверяется по синтаксису (регулярное выражение и фигурные скобки), а
/// не по каталогу переменных: набор <c>{переменных}</c> знает платформа-потребитель,
/// и хранилище правил не должно его ограничивать.
/// </remarks>
public sealed class LinkRuleService(
    ILinkRuleRepository repository,
    IBusinessActivityLogger activityLogger,
    TimeProvider timeProvider
)
{
    public async Task<LinkRuleSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
    {
        var rules = await repository.GetRulesAsync(cancellationToken) ?? [];
        var masterEnabled = await repository.IsMasterEnabledAsync(cancellationToken);

        return new LinkRuleSnapshot(masterEnabled, rules);
    }

    public async Task<OperationResult<LinkRule>> CreateAsync(
        LinkRuleInput input,
        CancellationToken cancellationToken
    )
    {
        var errors = ValidateInput(input);

        if (errors.Count > 0)
        {
            return OperationResult<LinkRule>.Fail(string.Join(" ", errors));
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var rule = new LinkRule
        {
            Id = Guid.CreateVersion7(),
            Name = input.Name!.Trim(),
            Order = input.Order,
            IsEnabled = input.IsEnabled,
            Pattern = input.Pattern!,
            Replacement = input.Replacement!,
            Action = input.Action,
            Platforms = input.Platforms,
            ChatScope = input.ChatScope,
            IgnoreBots = input.IgnoreBots,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            Chats = MapChats(input.Chats),
        };

        var created = await repository.CreateAsync(rule, cancellationToken);

        activityLogger.Log(
            new BusinessActivity
            {
                Category = "link-rules",
                Action = "rule-created",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "link-rule",
                SubjectId = created.Id.ToString(),
                Summary = "Правило замены ссылок создано.",
            }
        );

        return OperationResult<LinkRule>.Ok(created);
    }

    public async Task<OperationResult<LinkRule>> UpdateAsync(
        Guid id,
        LinkRuleInput input,
        CancellationToken cancellationToken
    )
    {
        var errors = ValidateInput(input);

        if (errors.Count > 0)
        {
            return OperationResult<LinkRule>.Fail(string.Join(" ", errors));
        }

        var changes = new LinkRule
        {
            Id = id,
            Name = input.Name!.Trim(),
            Order = input.Order,
            IsEnabled = input.IsEnabled,
            Pattern = input.Pattern!,
            Replacement = input.Replacement!,
            Action = input.Action,
            Platforms = input.Platforms,
            ChatScope = input.ChatScope,
            IgnoreBots = input.IgnoreBots,
            UpdatedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            Chats = MapChats(input.Chats),
        };

        var saved = await repository.UpdateAsync(id, changes, cancellationToken);

        if (saved is null)
        {
            return OperationResult<LinkRule>.Fail("Правило не найдено.");
        }

        activityLogger.Log(
            new BusinessActivity
            {
                Category = "link-rules",
                Action = "rule-updated",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "link-rule",
                SubjectId = saved.Id.ToString(),
                Summary = "Правило замены ссылок обновлено.",
            }
        );

        return OperationResult<LinkRule>.Ok(saved);
    }

    public async Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await repository.DeleteAsync(id, cancellationToken);

        if (!deleted)
        {
            return OperationResult.Fail("Правило не найдено.");
        }

        activityLogger.Log(
            new BusinessActivity
            {
                Category = "link-rules",
                Action = "rule-deleted",
                Outcome = BusinessActivityOutcome.Succeeded,
                ActorType = "admin",
                SubjectType = "link-rule",
                SubjectId = id.ToString(),
                Summary = "Правило замены ссылок удалено.",
            }
        );

        return OperationResult.Ok();
    }

    public async Task<OperationResult> SetMasterEnabledAsync(
        bool enabled,
        CancellationToken cancellationToken
    )
    {
        var current = await repository.IsMasterEnabledAsync(cancellationToken);

        if (current == enabled)
        {
            return OperationResult.Ok();
        }

        await repository.SetMasterEnabledAsync(
            enabled,
            timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken
        );

        // Одна запись на смену состояния: повторное «уже включено» — не событие.
        activityLogger.Log(
            new BusinessActivity
            {
                Category = "link-rules",
                Action = "master-switch",
                Summary = enabled
                    ? "Общий выключатель правил замены ссылок включён."
                    : "Общий выключатель правил замены ссылок выключен.",
                Outcome = BusinessActivityOutcome.Succeeded,
                SubjectType = "link-rules",
                Metadata = new Dictionary<string, string?>
                {
                    ["enabled"] = enabled ? "true" : "false",
                },
            }
        );

        return OperationResult.Ok();
    }

    public LinkRuleValidation Validate(string? pattern, string? replacement)
    {
        var errors = new List<string>();
        ValidateExpression(pattern, replacement, errors);

        return new LinkRuleValidation(errors.Count == 0, errors);
    }

    private static List<string> ValidateInput(LinkRuleInput input)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(input.Name))
        {
            errors.Add("Имя правила не может быть пустым.");
        }
        else if (input.Name.Trim().Length > 200)
        {
            errors.Add("Имя правила длиннее 200 символов.");
        }

        ValidateExpression(input.Pattern, input.Replacement, errors);

        if (input.Platforms == 0)
        {
            errors.Add("Выберите хотя бы одну платформу.");
        }

        var chats = input.Chats ?? [];

        if (input.ChatScope != LinkRuleChatScope.All && chats.Count == 0)
        {
            errors.Add("Для области, отличной от «все чаты», нужен хотя бы один чат.");
        }

        if (chats.Any(chat => string.IsNullOrWhiteSpace(chat.ExternalId)))
        {
            errors.Add("Идентификатор чата не может быть пустым.");
        }

        if (chats.Any(chat => chat.ExternalId?.Trim().Length > 64))
        {
            errors.Add("Идентификатор чата длиннее 64 символов.");
        }

        if (chats.Any(chat => chat.Title?.Trim().Length > 200))
        {
            errors.Add("Название чата длиннее 200 символов.");
        }

        if (chats.Any(chat => chat.Platform == 0))
        {
            errors.Add("Платформа чата не указана.");
        }

        return errors;
    }

    private static void ValidateExpression(
        string? pattern,
        string? replacement,
        List<string> errors
    )
    {
        // null — валидный шаблон; пустой и битый отвергаются движком.
        var patternError = LinkRuleEngine.ValidatePattern(pattern);

        if (patternError is not null)
        {
            errors.Add(patternError);
        }
        else if (pattern!.Length > 2000)
        {
            errors.Add("Шаблон длиннее 2000 символов.");
        }

        var replacementError = LinkRuleEngine.ValidateReplacement(replacement);

        if (replacementError is not null)
        {
            errors.Add(replacementError);
        }
        else if (replacement!.Length > 2000)
        {
            errors.Add("Текст замены длиннее 2000 символов.");
        }
    }

    private static List<LinkRuleChat> MapChats(IReadOnlyList<LinkRuleChatInput>? chats) =>
        (chats ?? [])
            .Select(chat => new LinkRuleChat
            {
                Id = Guid.CreateVersion7(),
                Platform = chat.Platform,
                ExternalId = chat.ExternalId!.Trim(),
                Title = chat.Title?.Trim() ?? string.Empty,
            })
            .ToList();
}
