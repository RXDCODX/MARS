namespace MARS.Commands.Domain.Entities;

/// <summary>
/// Пользовательский алиас персонажа. Хранится отдельно от ростера, чтобы
/// миграция могла засеять старые алиасы до первой синхронизации sitemap;
/// ссылочная целостность поддерживается кодом синхронизации и репозитория.
/// </summary>
public sealed class TekkenCharacterAlias
{
    public string CharacterSlug { get; set; } = string.Empty;
    public string Alias { get; set; } = string.Empty;
}
