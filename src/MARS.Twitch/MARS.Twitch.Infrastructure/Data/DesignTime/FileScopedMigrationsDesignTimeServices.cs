using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations.Design;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MARS.Twitch.Infrastructure.Data.DesignTime;

/// <summary>
/// Registers a migration code generator that emits file-scoped namespaces.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class FileScopedMigrationsDesignTimeServices : IDesignTimeServices
{
    public void ConfigureDesignTimeServices(IServiceCollection serviceCollection)
    {
        serviceCollection.Replace(
            ServiceDescriptor.Singleton<
                IMigrationsCodeGenerator,
                FileScopedCSharpMigrationsGenerator
            >()
        );
    }
}
