using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MARS.Platform.Infrastructure.Postgres.Extensions;

/// <inheritdoc cref="IMarsSchemaReady{TContext}"/>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class MarsSchemaReadySignal<TContext>(MarsSchemaMigrator<TContext> migrator)
    : IMarsSchemaReady<TContext>
    where TContext : DbContext
{
    public Task WaitAsync(CancellationToken cancellationToken) =>
        migrator.MigrateAsync(cancellationToken);
}
