namespace MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;

/// <summary>
/// Настройки runtime-слоя констант: имя файла и период перечитывания.
/// </summary>
public sealed class ConstantsOptions
{
    /// <summary>Имя файла констант; ищется вверх от каталога содержимого.</summary>
    public string FileName { get; set; } = ".constants";

    /// <summary>Период перечитывания файла и переопределений, секунды (5..3600).</summary>
    public int RefreshSeconds { get; set; } = 60;
}
