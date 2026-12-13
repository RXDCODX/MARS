using MARS.Shared.Kernel.Text;

namespace MARS.Platform.Infrastructure.Grpc.Settings;

/// <summary>
/// Снимок правил замены ссылок в том виде, в котором его получает потребитель:
/// общий выключатель и уже разобранные движком определения правил.
/// </summary>
public sealed record LinkRulesSnapshot(bool MasterEnabled, IReadOnlyList<LinkRuleDefinition> Rules)
{
    /// <summary>
    /// Снапшот «правил нет». Возвращается, когда сервис настроек ещё не завёл ни одного
    /// правила и отвечает NotFound.
    /// </summary>
    public static LinkRulesSnapshot Empty { get; } = new(false, Array.Empty<LinkRuleDefinition>());
}
