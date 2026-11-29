using System;
using System.Linq;
using System.Reflection;
using Mapster;
using MARS.Shared.Kernel.Contracts;

namespace MARS.TestKit;

/// <summary>
/// Проверка полноты и корректности контрактных преобразований Mapster.
/// Используется в тестах сервисов вместе с MarsContractMappingAttribute.
/// </summary>
public static class ContractMappingVerifier
{
    /// <summary>
    /// Проверяет полное преобразование Entity -> DTO: все data-поля источника
    /// должны иметь поле с тем же именем в destination, а конфигурация должна
    /// успешно компилироваться и выполнять преобразование.
    /// </summary>
    public static void VerifyFullMapping<TSource, TDestination>(TypeAdapterConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        var sourceType = typeof(TSource);
        var destinationType = typeof(TDestination);

        var sourceProperties = GetMappedSourceProperties(sourceType);
        var destinationNames = destinationType
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.CanWrite)
            .Select(property => property.Name)
            .ToHashSet(StringComparer.Ordinal);

        var missing = sourceProperties
            .Select(property => property.Name)
            .Where(name => !destinationNames.Contains(name))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        if (missing.Length > 0)
        {
            throw new InvalidOperationException(
                $"Mapping {sourceType.FullName} -> {destinationType.FullName} lost source field(s): "
                    + string.Join(", ", missing)
            );
        }

        config.Compile(sourceType, destinationType);
        TryMap(sourceType, destinationType, config);
    }

    /// <summary>
    /// Проверяет, что конфигурация преобразования компилируется и выполняется.
    /// Используется для проекций, команд и wire-преобразований, где полное
    /// совпадение полей не требуется.
    /// </summary>
    public static void VerifyMapping<TSource, TDestination>(TypeAdapterConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        var sourceType = typeof(TSource);
        var destinationType = typeof(TDestination);

        config.Compile(sourceType, destinationType);
        TryMap(sourceType, destinationType, config);
    }

    private static PropertyInfo[] GetMappedSourceProperties(Type sourceType) =>
        sourceType
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.CanRead)
            .Where(property => property.GetCustomAttribute<MarsContractIgnoreAttribute>() is null)
            .ToArray();

    private static void TryMap(Type sourceType, Type destinationType, TypeAdapterConfig config)
    {
        try
        {
            var source = Activator.CreateInstance(sourceType);
            if (source is null)
            {
                return;
            }

            source.Adapt(destinationType, config);
        }
        catch (MissingMethodException)
        {
            // Тип без публичного конструктора без параметров всё равно проверяется
            // компиляцией выражения; runtime-создание для него не требуется.
        }
    }
}
