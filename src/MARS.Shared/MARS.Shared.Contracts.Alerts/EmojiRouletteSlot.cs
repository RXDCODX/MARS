namespace MARS.Shared.Contracts.Alerts;

/// <summary>
/// Один барабан эмодзи-рулетки: выпавшее эмодзи и его источник.
/// </summary>
public sealed class EmojiRouletteSlot
{
    /// <summary>Провайдер эмодзи.</summary>
    public string Provider { get; set; } = string.Empty;

    /// <summary>Область видимости эмодзи: глобальная или канала.</summary>
    public string Scope { get; set; } = string.Empty;

    /// <summary>Идентификатор эмодзи у провайдера.</summary>
    public string EmoteId { get; set; } = string.Empty;

    /// <summary>Отображаемое имя эмодзи.</summary>
    public string Name { get; set; } = string.Empty;
}
