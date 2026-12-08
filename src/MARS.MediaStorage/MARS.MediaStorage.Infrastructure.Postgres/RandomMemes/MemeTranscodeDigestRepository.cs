using System.Diagnostics.CodeAnalysis;
using MARS.MediaStorage.Application.Media;
using MARS.MediaStorage.Domain.Entities;
using MARS.MediaStorage.Infrastructure.Postgres.Data;
using Microsoft.EntityFrameworkCore;

namespace MARS.MediaStorage.Infrastructure.Postgres.RandomMemes;

[ExcludeFromCodeCoverage]
public sealed class MemeTranscodeDigestRepository(IDbContextFactory<MediaStorageDbContext> factory)
    : IMemeTranscodeDigestRepository
{
    public async Task AddAsync(
        MemeTranscodeConversion conversion,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.MemeTranscodeConversions.Add(conversion);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MemeTranscodeConversion>> GetUndeliveredAsync(
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        return await db
            .MemeTranscodeConversions.AsNoTracking()
            .Where(conversion => conversion.DeliveredAtUtc == null)
            .OrderBy(conversion => conversion.OccurredAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<DateTimeOffset?> GetLastDeliveredAtAsync(
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        return await db
            .MemeTranscodeConversions.AsNoTracking()
            .Where(conversion => conversion.DeliveredAtUtc != null)
            .OrderByDescending(conversion => conversion.DeliveredAtUtc)
            .Select(conversion => conversion.DeliveredAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task MarkDeliveredAsync(
        IReadOnlyList<Guid> ids,
        DateTimeOffset deliveredAtUtc,
        CancellationToken cancellationToken = default
    )
    {
        if (ids.Count == 0)
        {
            return;
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        await db
            .MemeTranscodeConversions.Where(conversion =>
                ids.Contains(conversion.Id) && conversion.DeliveredAtUtc == null
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters.SetProperty(conversion => conversion.DeliveredAtUtc, deliveredAtUtc),
                cancellationToken
            );
    }

    public async Task<int> DeleteDeliveredBeforeAsync(
        DateTimeOffset cutoffUtc,
        CancellationToken cancellationToken = default
    )
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        return await db
            .MemeTranscodeConversions.Where(conversion =>
                conversion.DeliveredAtUtc != null && conversion.DeliveredAtUtc < cutoffUtc
            )
            .ExecuteDeleteAsync(cancellationToken);
    }
}
