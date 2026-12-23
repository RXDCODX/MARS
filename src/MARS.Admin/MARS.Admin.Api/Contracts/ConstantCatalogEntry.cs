namespace MARS.Admin.Api.Contracts;

/// <summary>
/// Строка каталога констант: значение по умолчанию из <c>.constants</c>,
/// текущее переопределение и описание.
/// </summary>
/// <remarks>
/// <see cref="Orphan"/> — переопределение, чьего ключа уже нет в файле
/// констант. Такие строки остаются читаемыми и удаляемыми, иначе старое
/// значение застряло бы в базе навсегда.
/// </remarks>
public sealed record ConstantCatalogEntry
{
    public required string Key { get; init; }
    public string? Value { get; init; }
    public string? Description { get; init; }
    public string? CsharpReference { get; init; }
    public string? OverrideValue { get; init; }
    public bool Orphan { get; init; }
}
