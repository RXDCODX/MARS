using System.ComponentModel.DataAnnotations;

namespace MARS.Admin.Domain.Entities;

/// <summary>
/// Runtime-переопределение значения из <c>.constants</c>.
/// </summary>
/// <remarks>
/// Ключ совпадает с ключом файла констант. Строка живёт и для устаревшего
/// ключа, которого в файле уже нет: иначе значение нельзя было бы прочитать
/// или удалить через панель.
/// </remarks>
public class ConstantOverride
{
    [Key]
    public required string Key { get; set; }

    public string? Value { get; set; }
    public string? Description { get; set; }
    public DateTime UpdatedAt { get; set; }
}
