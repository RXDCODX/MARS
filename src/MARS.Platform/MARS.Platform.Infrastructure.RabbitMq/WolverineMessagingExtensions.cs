using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MARS.Platform.Infrastructure.Web.AspNetCore.Configuration;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Contracts.Messaging;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;
using Wolverine.RabbitMQ;
using Wolverine.Transports;

namespace MARS.Platform.Infrastructure.RabbitMq;

/// <summary>
/// Регистрация Wolverine поверх RabbitMQ и автоматическое построение маршрутов
/// по типизированным Listener и сообщениям, реализующим IMarsEventMessage.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class WolverineMessagingExtensions
{
    /// <summary>
    /// Подключает шину для сервиса. Если адрес RabbitMQ не задан, Wolverine
    /// не регистрируется — сервисы без брокера продолжают запускаться автономно.
    /// </summary>
    /// <param name="additionalApplicationAssemblies">
    /// Дополнительные сборки, в которых нужно искать реализации <see cref="IMarsEventListener{TMessage}"/>
    /// и контракты сообщений <see cref="IMarsEventMessage"/> (например, MARS.Shared.Contracts.Alerts).
    /// Используются вместе с основной сборкой приложения.
    /// </param>
    public static WebApplicationBuilder AddMarsWolverine(
        this WebApplicationBuilder builder,
        string serviceName,
        Assembly applicationAssembly,
        params Assembly[] additionalApplicationAssemblies
    )
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ArgumentNullException.ThrowIfNull(applicationAssembly);
        ArgumentNullException.ThrowIfNull(additionalApplicationAssemblies);
        foreach (var assembly in additionalApplicationAssemblies)
        {
            ArgumentNullException.ThrowIfNull(assembly);
        }

        var configuredHost = builder.Configuration[$"{RabbitMqOptionsConstants.SectionName}:Host"];

        if (!string.IsNullOrWhiteSpace(configuredHost))
        {
            var connection = RabbitMqConnectionFactory.CreateOptions(builder.Configuration);

            builder.Services.AddWolverine(options =>
            {
                options.ServiceName = serviceName;
                options.ApplicationAssembly = applicationAssembly;

                // Единственная точка, видящая все исходящие конверты: считает
                // публикации MARS-событий для дашборда.
                options.MetadataRules.Add(new RabbitMqPublishedMetricRule());

                ConfigureDiscovery(options, applicationAssembly, additionalApplicationAssemblies);
                ConfigureRabbitMq(
                    options,
                    serviceName,
                    connection,
                    applicationAssembly,
                    additionalApplicationAssemblies
                );
            });
        }

        return builder;
    }

    private static void ConfigureDiscovery(
        WolverineOptions options,
        Assembly applicationAssembly,
        IEnumerable<Assembly> additionalApplicationAssemblies
    )
    {
        options.Discovery.DisableConventionalDiscovery();
        options.Discovery.CustomizeHandlerDiscovery(discovery =>
            discovery.Includes.Implements<IMarsListener>()
        );

        // В 6.x по умолчанию MultipleHandlerBehavior = ClassicCombineIntoOneLogicalHandler:
        // все обработчики одного типа сообщения склеиваются в один логический handler с
        // общим конструктором. Если у разных обработчиков разные зависимости,
        // JasperFx ломает цепочку ConstructorFrame при генерации кода («Frame chain is being re-arranged»),
        // и сообщение уходит в error queue. Separated даёт каждому обработчику свой
        // chain и свою очередь — это и режим по умолчанию в Wolverine 7.0.
        options.MultipleHandlerBehavior = MultipleHandlerBehavior.Separated;

        // Часть зависимостей обработчиков разрешается через service location;
        // это не меняет режим Separated и не возвращает ClassicCombineIntoOneLogicalHandler.
        options.ServiceLocationPolicy = JasperFx
            .CodeGeneration
            .Model
            .ServiceLocationPolicy
            .AlwaysAllowed;
        options.Discovery.IncludeAssembly(applicationAssembly);

        // Слушатель переопределений констант живёт в этой инфраструктурной сборке,
        // а не в сборке сервиса, поэтому discovery должен видеть и её.
        options.Discovery.IncludeAssembly(typeof(ConstantOverrideChangedListener).Assembly);

        foreach (var assembly in additionalApplicationAssemblies)
        {
            options.Discovery.IncludeAssembly(assembly);
        }
    }

    private static void ConfigureRabbitMq(
        WolverineOptions options,
        string serviceName,
        RabbitMqOptions connection,
        Assembly applicationAssembly,
        IEnumerable<Assembly> additionalApplicationAssemblies
    )
    {
        options
            .UseRabbitMq(factory =>
                RabbitMqConnectionFactory.Apply(factory, connection, serviceName)
            )
            .AutoProvision()
            .EnableEnhancedDeadLettering()
            .CustomizeDeadLetterQueueing(
                new DeadLetterQueue(MarsQueues.DeadLetterQueueForService(serviceName))
            )
            .ConfigureChannelCreation(channel =>
            {
                channel.PublisherConfirmationsEnabled = true;
                channel.PublisherConfirmationTrackingEnabled = true;
            })
            .UseConventionalRouting(
                NamingSource.FromHandlerType,
                convention =>
                {
                    convention.OnlyApplyToInboundMessages();
                    convention.QueueNameForListener(listenerType =>
                        MarsQueues.QueueNameForListener(listenerType, serviceName)
                    );

                    // Wolverine по умолчанию привязывает листенер к exchange с полным
                    // именем CLR-типа, а ConfigurePublishing публикует в mars.{message}.
                    // Без этой строки публикация и подписка расходятся по разным exchange.
                    convention.ExchangeNameForSending(MarsMessageNaming.ExchangeNameFor);
                }
            );

        ConfigurePublishing(options, applicationAssembly, additionalApplicationAssemblies);
    }

    /// <summary>
    /// Регистрирует исходящий маршрут для каждого конкретного класса-контракта
    /// из сборок MARS.Shared.Contracts*, реализующего IMarsEventMessage.
    /// </summary>
    private static void ConfigurePublishing(
        WolverineOptions options,
        Assembly applicationAssembly,
        IEnumerable<Assembly> additionalApplicationAssemblies
    )
    {
        var contractTypes = new[] { typeof(IMarsEventMessage).Assembly, applicationAssembly }
            .Concat(additionalApplicationAssemblies)
            .Where(assembly =>
                assembly
                    .GetName()
                    .Name?.StartsWith("MARS.Shared.Contracts", StringComparison.Ordinal) == true
            )
            .Distinct()
            .SelectMany(assembly => assembly.GetTypes());

        var contracts = DiscoverMessageContracts(contractTypes);

        foreach (var contract in contracts)
        {
            options.PublishMessage(contract.Type).ToRabbitExchange(contract.ExchangeName);
        }
    }

    internal static IReadOnlyList<MessageContract> DiscoverMessageContracts(
        IEnumerable<Type> contractTypes
    )
    {
        ArgumentNullException.ThrowIfNull(contractTypes);

        var contracts = contractTypes
            .Where(type =>
                type is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false }
                && typeof(IMarsEventMessage).IsAssignableFrom(type)
            )
            .Select(type => new MessageContract(type, MarsMessageNaming.ExchangeNameFor(type)))
            .ToArray();

        var duplicateExchangeNames = contracts
            .GroupBy(contract => contract.ExchangeName, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToArray();

        if (duplicateExchangeNames.Length > 0)
        {
            throw new InvalidOperationException(
                "Duplicate RabbitMQ message exchange names detected: "
                    + string.Join(", ", duplicateExchangeNames)
            );
        }

        return contracts;
    }

    internal sealed record MessageContract(Type Type, string ExchangeName);
}
