namespace MARS.Discord.Application.Ports;

/// <summary>
/// Источник правил замены ссылок для Discord. Application не знает, откуда они
/// приходят: реализация может читать gRPC сервиса настроек или отдавать
/// локальный набор.
/// </summary>
public interface ILinkRuleProvider
{
    /// <summary>
    /// Снимок правил. Сбой источника не должен ронять обработку сообщений:
    /// реализация возвращает последний удачный снимок или пустой набор.
    /// </summary>
    Task<LinkRulesView> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Загрузка правил для догона: отличает недоступность источника от
    /// штатного пустого или выключенного набора. <c>null</c> — правила
    /// получить не удалось, и повторять попытку должен вызывающий.
    /// </summary>
    Task<LinkRulesView?> TryLoadAsync(CancellationToken cancellationToken = default);
}
