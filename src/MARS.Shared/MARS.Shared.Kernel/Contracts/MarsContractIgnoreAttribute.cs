using System;

namespace MARS.Shared.Kernel.Contracts;

/// <summary>
/// Явно исключает член из полноты контрактного преобразования.
/// Причина обязательна: она фиксирует, почему поле не переносится
/// (навигация EF, секрет, вычисляемое/внутреннее поле и т.д.).
/// </summary>
[AttributeUsage(
    AttributeTargets.Property | AttributeTargets.Field,
    AllowMultiple = false,
    Inherited = true
)]
public sealed class MarsContractIgnoreAttribute : Attribute
{
    public MarsContractIgnoreAttribute(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("Ignore reason must not be empty.", nameof(reason));
        }

        Reason = reason;
    }

    public string Reason { get; }
}
