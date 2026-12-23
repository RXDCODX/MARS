namespace MARS.Twitch.Models;

/// <summary>
/// Эмодзи из общего каталога Twitch: провайдер, область действия,
/// идентификатор и имя. Используется мини-игрой «Эмодзи-рулетка»,
/// чтобы выбрать эмодзи для барабанов.
/// </summary>
public sealed record EmoteCatalogItemDto
{
    public string Provider { get; init; } = string.Empty;

    public string Scope { get; init; } = string.Empty;

    public string EmoteId { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;
}
