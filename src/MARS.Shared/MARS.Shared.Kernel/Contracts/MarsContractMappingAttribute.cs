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

public enum ContractMappingMode
{
    /// <summary>
    /// Полное преобразование Entity -> DTO: все data-поля Entity должны
    /// присутствовать в DTO.
    /// </summary>
    Full = 0,

    /// <summary>
    /// Составная проекция, где destination намеренно содержит подмножество
    /// или вычисляемые поля. Полнота проверяется через явный набор полей.
    /// </summary>
    Projection = 1,

    /// <summary>
    /// Обратное преобразование DTO -> Entity, разрешённое только для безопасных
    /// команд и новых/patch-сущностей.
    /// </summary>
    Command = 2,

    /// <summary>
    /// Преобразование DTO <-> generated Protobuf на границе gRPC.
    /// </summary>
    Wire = 3,
}
