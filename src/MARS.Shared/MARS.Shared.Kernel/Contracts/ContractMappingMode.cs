namespace MARS.Shared.Kernel.Contracts;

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
