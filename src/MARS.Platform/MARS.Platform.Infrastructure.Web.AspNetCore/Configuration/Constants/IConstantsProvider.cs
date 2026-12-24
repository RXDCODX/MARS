using System;
using System.Collections.Generic;

namespace MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;

/// <summary>
/// Действующие значения констант после слияния переопределений, окружения и
/// файла <c>.constants</c>.
/// </summary>
public interface IConstantsProvider
{
    IReadOnlyDictionary<string, string> Values { get; }

    string? Get(string key);

    /// <summary>Данные применены заново: значения могли измениться.</summary>
    event Action? Changed;
}
