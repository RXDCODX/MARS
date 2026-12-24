namespace MARS.Shared.Contracts.Messaging;

/// <summary>
/// Изменение runtime-переопределения константы.
/// Направление: <c>ИЗ MARS.Admin => В MARS.*</c>.
/// </summary>
/// <remarks>
/// Значение не секрет, но в логи не пишется: журналируются только ключ и вид
/// изменения. Константы общие для стендов, поэтому событие несёт новое
/// действующее значение целиком, а не ссылку на него.
/// </remarks>
public sealed class ConstantOverrideChangedEvent : IMarsEventMessage
{
    /// <summary>Ключ константы, UPPER_SNAKE.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Новое значение; для удаления не используется.</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary><c>updated</c> или <c>deleted</c>.</summary>
    public string ChangeKind { get; set; } = string.Empty;
}
