using System;
using System.Collections.Generic;
using Microsoft.Extensions.Configuration;

namespace MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;

/// <summary>
/// Провайдер конфигурации поверх действующих значений констант.
/// </summary>
public sealed class ConstantsConfigurationProvider : ConfigurationProvider
{
    /// <summary>
    /// Заменяет данные провайдера и уведомляет подписчиков (IOptionsMonitor,
    /// change token конфигурации) без пересоздания хоста.
    /// </summary>
    public void Apply(IReadOnlyDictionary<string, string> configurationValues)
    {
        ArgumentNullException.ThrowIfNull(configurationValues);

        var data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var pair in configurationValues)
        {
            data[pair.Key] = pair.Value;
        }

        Data = data;
        OnReload();
    }
}
