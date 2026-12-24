using System;
using Microsoft.Extensions.Configuration;

namespace MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;

/// <summary>
/// Источник конфигурации, отдающий уже созданный
/// <see cref="ConstantsConfigurationProvider"/>: тот же экземпляр применяет
/// runtime-обновления.
/// </summary>
public sealed class ConstantsConfigurationSource(ConstantsConfigurationProvider provider)
    : IConfigurationSource
{
    public IConfigurationProvider Build(IConfigurationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return provider;
    }
}
