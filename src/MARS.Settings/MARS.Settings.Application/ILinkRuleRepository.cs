using MARS.Settings.Domain;

namespace MARS.Settings.Application;

/// <summary>Порт хранения правил замены ссылок.</summary>
public interface ILinkRuleRepository
{
    /// <summary>Все правила в порядке применения, с чатами.</summary>
    Task<IReadOnlyList<LinkRule>> GetRulesAsync(CancellationToken cancellationToken);

    /// <summary>Текущее состояние общего выключателя; при отсутствии строки — включён.</summary>
    Task<bool> IsMasterEnabledAsync(CancellationToken cancellationToken);

    Task<LinkRule> CreateAsync(LinkRule rule, CancellationToken cancellationToken);

    /// <summary>
    /// Перезаписывает правило и заменяет его чаты. <c>null</c> — правила с таким
    /// идентификатором нет.
    /// </summary>
    Task<LinkRule?> UpdateAsync(Guid id, LinkRule changes, CancellationToken cancellationToken);

    /// <summary><c>false</c> — правила с таким идентификатором нет.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);

    Task SetMasterEnabledAsync(
        bool enabled,
        DateTime updatedAtUtc,
        CancellationToken cancellationToken
    );
}
