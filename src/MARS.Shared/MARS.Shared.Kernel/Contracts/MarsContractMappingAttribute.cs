using System;

namespace MARS.Shared.Kernel.Contracts;

/// <summary>
/// Объявляет пару контрактных типов, для которой Mapster-профиль содержит
/// явное преобразование. Используется как реестр миграции и проверки CI:
/// новая пара Entity/DTO без этого атрибута и без явного operational-исключения
/// считается незарегистрированным контрактом.
/// </summary>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Method,
    AllowMultiple = true,
    Inherited = false
)]
public sealed class MarsContractMappingAttribute : Attribute
{
    public MarsContractMappingAttribute(
        Type sourceType,
        Type destinationType,
        ContractMappingMode mode
    )
    {
        SourceType = sourceType;
        DestinationType = destinationType;
        Mode = mode;
    }

    public Type SourceType { get; }

    public Type DestinationType { get; }

    public ContractMappingMode Mode { get; }
}
