using MARS.Settings.Application;
using MARS.Settings.Domain;
using MARS.Settings.Infrastructure.Postgres.Data;
using MARS.Shared.Constants.Settings;
using Microsoft.EntityFrameworkCore;

namespace MARS.Settings.Infrastructure.Postgres.Repositories;

/// <summary>Хранилище правил поверх собственной базы сервиса.</summary>
public sealed class LinkRuleRepository(IDbContextFactory<SettingsDbContext> contextFactory)
    : ILinkRuleRepository
{
    public async Task<IReadOnlyList<LinkRule>> GetRulesAsync(CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await context
            .LinkRules.AsNoTracking()
            // Порядок чатов задаётся здесь: без него Postgres отдаёт строки в
            // произвольном порядке, и панель показывает их «прыгающими».
            .Include(rule =>
                rule.Chats.OrderBy(chat => chat.Title)
                    .ThenBy(chat => chat.ExternalId)
                    .ThenBy(chat => chat.Id)
            )
            .OrderBy(rule => rule.Order)
            .ThenBy(rule => rule.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> IsMasterEnabledAsync(CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var state = await context
            .LinkRuleGlobalStates.AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.Id == LinkRuleGlobalStateConstants.SingletonId,
                cancellationToken
            );

        // Отсутствие строки — это «включено»: правило без явного запрета работает.
        return state?.IsEnabled ?? true;
    }

    public async Task<LinkRule> CreateAsync(LinkRule rule, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        context.LinkRules.Add(rule);
        await context.SaveChangesAsync(cancellationToken);

        return rule;
    }

    public async Task<LinkRule?> UpdateAsync(
        Guid id,
        LinkRule changes,
        CancellationToken cancellationToken
    )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var existing = await context
            .LinkRules.Include(rule => rule.Chats)
            .FirstOrDefaultAsync(rule => rule.Id == id, cancellationToken);

        if (existing is null)
        {
            return null;
        }

        existing.Name = changes.Name;
        existing.Order = changes.Order;
        existing.IsEnabled = changes.IsEnabled;
        existing.Pattern = changes.Pattern;
        existing.Replacement = changes.Replacement;
        existing.Action = changes.Action;
        existing.Platforms = changes.Platforms;
        existing.ChatScope = changes.ChatScope;
        existing.IgnoreBots = changes.IgnoreBots;
        existing.UpdatedAtUtc = changes.UpdatedAtUtc;

        // Чаты заменяются целиком: «обновить по идентификатору» потребовало бы,
        // чтобы клиент присылал чужие идентификаторы, которых он не знает.
        context.LinkRuleChats.RemoveRange(existing.Chats);
        var chats = changes
            .Chats.Select(chat => new LinkRuleChat
            {
                Id = chat.Id,
                RuleId = id,
                Platform = chat.Platform,
                ExternalId = chat.ExternalId,
                Title = chat.Title,
            })
            .ToList();
        existing.Chats = chats;
        context.LinkRuleChats.AddRange(chats);

        await context.SaveChangesAsync(cancellationToken);

        return existing;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var deleted = await context
            .LinkRules.Where(rule => rule.Id == id)
            .ExecuteDeleteAsync(cancellationToken);

        return deleted > 0;
    }

    public async Task SetMasterEnabledAsync(
        bool enabled,
        DateTime updatedAtUtc,
        CancellationToken cancellationToken
    )
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var state = await context.LinkRuleGlobalStates.FirstOrDefaultAsync(
            item => item.Id == LinkRuleGlobalStateConstants.SingletonId,
            cancellationToken
        );

        if (state is null)
        {
            context.LinkRuleGlobalStates.Add(
                new LinkRuleGlobalState
                {
                    Id = LinkRuleGlobalStateConstants.SingletonId,
                    IsEnabled = enabled,
                    UpdatedAtUtc = updatedAtUtc,
                }
            );
        }
        else
        {
            state.IsEnabled = enabled;
            state.UpdatedAtUtc = updatedAtUtc;
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
