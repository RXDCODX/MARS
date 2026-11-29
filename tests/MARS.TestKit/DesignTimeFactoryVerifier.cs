using System.Reflection;
using MARS.Twitch.Infrastructure.Data.DesignTime;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations.Design;
using Microsoft.Extensions.DependencyInjection;

namespace MARS.TestKit;

/// <summary>
/// Фабрики контекста для времени разработки собираются и возвращают контекст.
/// Проверяется также регистрация file-scoped генератора: иначе проблема проявится
/// только после ручного запуска <c>dotnet ef migrations add</c>.
/// </summary>
public static class DesignTimeFactoryVerifier
{
    /// <summary>
    /// Прогоняет все <see cref="IDesignTimeDbContextFactory{TContext}"/> сборки.
    /// Возвращает список неудач; пустой — успех.
    /// </summary>
    public static IReadOnlyList<string> Verify(string assemblyName)
    {
        var assembly = Assembly.Load(assemblyName);
        var failures = new List<string>();
        var checkedFactories = 0;

        foreach (
            var type in assembly
                .GetExportedTypes()
                .Where(type =>
                    !type.IsAbstract
                    && type.GetInterfaces()
                        .Any(@interface =>
                            @interface.IsGenericType
                            && @interface.GetGenericTypeDefinition()
                                == typeof(IDesignTimeDbContextFactory<>)
                        )
                )
                .OrderBy(type => type.FullName, StringComparer.Ordinal)
        )
        {
            checkedFactories++;

            var failure = Check(type);
            if (failure is not null)
            {
                failures.Add(failure);
            }
        }

        if (checkedFactories == 0)
        {
            failures.Add($"{assemblyName}: фабрик контекста для scaffold-миграций не найдено.");
        }

        var generatorFailure = CheckFileScopedMigrationsGenerator(assembly, assemblyName);
        if (generatorFailure is not null)
        {
            failures.Add(generatorFailure);
        }

        return failures;
    }

    private static string? CheckFileScopedMigrationsGenerator(
        Assembly assembly,
        string assemblyName
    )
    {
        var expectedReference =
            $"{typeof(FileScopedMigrationsDesignTimeServices).FullName}, {assembly.GetName().Name}";
        if (
            !assembly
                .GetCustomAttributes<DesignTimeServicesReferenceAttribute>()
                .Any(attribute => attribute.TypeName == expectedReference)
        )
        {
            return $"{assemblyName}: file-scoped design-time services reference не добавлен к сборке.";
        }

        var designTimeServicesType = assembly.GetType(
            typeof(FileScopedMigrationsDesignTimeServices).FullName!
        );
        if (designTimeServicesType is null)
        {
            return $"{assemblyName}: file-scoped design-time services не найдены.";
        }

        try
        {
            if (
                Activator.CreateInstance(designTimeServicesType)
                is not IDesignTimeServices designTimeServices
            )
            {
                return $"{assemblyName}: не удалось создать file-scoped design-time services.";
            }

            var services = new ServiceCollection();
            designTimeServices.ConfigureDesignTimeServices(services);

            var generatorRegistration = services.LastOrDefault(service =>
                service.ServiceType == typeof(IMigrationsCodeGenerator)
            );
            if (
                generatorRegistration?.ImplementationType?.FullName
                != typeof(FileScopedCSharpMigrationsGenerator).FullName
            )
            {
                return $"{assemblyName}: file-scoped migrations code generator не зарегистрирован.";
            }
        }
        catch (Exception exception)
        {
            return $"{assemblyName}: {exception.GetType().Name}: {exception.Message}";
        }

        var blockScopedCode = string.Join(
            Environment.NewLine,
            [
                "using Microsoft.EntityFrameworkCore.Migrations;",
                "",
                "#nullable disable",
                "",
                "namespace MARS.Tests.Migrations",
                "{",
                "    public partial class InitialMigration : Migration",
                "    {",
                "    }",
                "}",
                "",
            ]
        );
        var fileScopedCode = string.Join(
            Environment.NewLine,
            [
                "using Microsoft.EntityFrameworkCore.Migrations;",
                "",
                "#nullable disable",
                "",
                "namespace MARS.Tests.Migrations;",
                "",
                "public partial class InitialMigration : Migration",
                "{",
                "}",
                "",
            ]
        );

        return
            FileScopedCSharpMigrationsGenerator.ToFileScopedNamespace(blockScopedCode)
            == fileScopedCode
            ? null
            : $"{assemblyName}: block-scoped namespace не преобразуется в file-scoped.";
    }

    private static string? Check(Type type)
    {
        string? failure = null;

        try
        {
            var factory = Activator.CreateInstance(type);
            if (factory is null)
            {
                failure = $"{type.Name}: не создалась.";
            }
            else
            {
                var method = type.GetMethod(
                    "CreateDbContext",
                    BindingFlags.Public | BindingFlags.Instance
                );
                if (method is null)
                {
                    failure = $"{type.Name}: нет метода CreateDbContext.";
                }
                else
                {
                    var context = method.Invoke(factory, [Array.Empty<string>()]) as DbContext;
                    if (context is null)
                    {
                        failure = $"{type.Name}: CreateDbContext вернул null.";
                    }
                    else
                    {
                        if (!context.Database.IsRelational())
                        {
                            failure =
                                $"{type.Name}: провайдер не реляционный — миграции не создадутся.";
                        }

                        context.Dispose();
                    }
                }
            }
        }
        catch (Exception exception)
        {
            failure = exception is TargetInvocationException { InnerException: { } inner }
                ? $"{type.Name}: {inner.GetType().Name}: {inner.Message.Split('\n')[0]}"
                : $"{type.Name}: {exception.GetType().Name}: {exception.Message.Split('\n')[0]}";
        }

        return failure;
    }
}
