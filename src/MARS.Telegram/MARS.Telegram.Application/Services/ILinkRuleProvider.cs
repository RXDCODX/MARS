using MARS.Shared.Kernel.Text;

namespace MARS.Telegram.Application.Services;

/// <summary>
/// Источник правил замены ссылок. Кэш и сетевой вызов живут в реализации, а
/// обработчики видят только готовый снимок.
/// </summary>
public interface ILinkRuleProvider
{
    Task<LinkRulesView> GetAsync(CancellationToken cancellationToken = default);
}
