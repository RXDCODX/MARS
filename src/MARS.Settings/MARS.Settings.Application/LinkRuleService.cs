using MARS.Settings.Domain;
using MARS.Shared.Kernel;
using MARS.Shared.Kernel.Observability;
using MARS.Shared.Kernel.Text;

namespace MARS.Settings.Application;

/// <summary>
/// Сценарии панели: CRUD правил и общий выключатель.
/// </summary>
/// <remarks>
/// Имена переменных замены приходят аргументом: какие переменные умеет
/// подставлять потребитель, знает его платформа, а не сервис настроек.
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
        IReadOnlyCollection<string> knownVariables,
        CancellationToken cancellationToken
    )
    {
        var errors = ValidateInput(input, knownVariables);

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

        return OperationResult<LinkRule>.Ok(await repository.CreateAsync(rule, cancellationToken));
    }

    public async Task<OperationResult<LinkRule>> UpdateAsync(
        Guid id,
        LinkRuleInput input,
        IReadOnlyCollection<string> knownVariables,
        CancellationToken cancellationToken
    )
    {
        var errors = ValidateInput(input, knownVariables);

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

        return saved is null
            ? OperationResult<LinkRule>.Fail("Правило не найдено.")
            : OperationResult<LinkRule>.Ok(saved);
    }

    public async Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await repository.DeleteAsync(id, cancellationToken);

        return deleted ? OperationResult.Ok() : OperationResult.Fail("Правило не найдено.");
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

    public LinkRuleValidation Validate(
        string? pattern,
        string? replacement,
        IReadOnlyCollection<string> knownVariables
    )
    {
        var errors = new List<string>();
        ValidateExpression(pattern, replacement, knownVariables, errors);

        return new LinkRuleValidation(errors.Count == 0, errors);
    }

    private static List<string> ValidateInput(
        LinkRuleInput input,
        IReadOnlyCollection<string> knownVariables
    )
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

        ValidateExpression(input.Pattern, input.Replacement, knownVariables, errors);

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
        IReadOnlyCollection<string> knownVariables,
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

        if (string.IsNullOrWhiteSpace(replacement))
        {
            errors.Add("Текст замены не может быть пустым.");
            return;
        }

        if (replacement.Length > 2000)
        {
            errors.Add("Текст замены длиннее 2000 символов.");
        }

        foreach (
            var variable in LinkRuleEngine.FindUnknownVariables(replacement, knownVariables ?? [])
        )
        {
            errors.Add($"Неизвестная переменная {{{variable}}}.");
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
