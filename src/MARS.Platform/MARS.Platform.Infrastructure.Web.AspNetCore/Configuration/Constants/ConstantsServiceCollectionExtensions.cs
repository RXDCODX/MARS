using System;
using MARS.Shared.Constants.Platform;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace MARS.Platform.Infrastructure.Web.AspNetCore.Configuration.Constants;

/// <summary>
/// Регистрация runtime-слоя констант.
/// </summary>
public static class ConstantsServiceCollectionExtensions
{
    /// <summary>
    /// Подключает провайдер констант: файл <c>.constants</c>, значения окружения
    /// и runtime-переопределения. Работает и без gRPC/RabbitMQ: тогда остаётся
    /// <see cref="NullConstantsOverrideSource"/>.
    /// </summary>
    public static IServiceCollection AddMarsConstants(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment
    )
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services
            .AddOptions<ConstantsOptions>()
            .Bind(configuration.GetSection(ConstantsOptionsConstants.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<ConstantsOptions>, ConstantsOptionsValidator>();

        services.TryAddSingleton<IConstantsOverrideSource, NullConstantsOverrideSource>();

        var configurationProvider = new ConstantsConfigurationProvider();
        services.AddSingleton(configurationProvider);
        services.AddSingleton<ConstantsProvider>();
        services.AddSingleton<IConstantsProvider>(sp => sp.GetRequiredService<ConstantsProvider>());
        services.AddSingleton<IConstantsOverrideApplier>(sp =>
            sp.GetRequiredService<ConstantsProvider>()
        );
        services.AddHostedService(sp => sp.GetRequiredService<ConstantsProvider>());

        if (configuration is IConfigurationBuilder builder)
        {
            builder.Add(new ConstantsConfigurationSource(configurationProvider));
        }

        return services;
    }

    private sealed class ConstantsOptionsValidator : IValidateOptions<ConstantsOptions>
    {
        public ValidateOptionsResult Validate(string? name, ConstantsOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);

            return options.RefreshSeconds is >= 5 and <= 3600
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail(
                    $"{ConstantsOptionsConstants.SectionName}:RefreshSeconds должен быть в диапазоне 5..3600."
                );
        }
    }
}
