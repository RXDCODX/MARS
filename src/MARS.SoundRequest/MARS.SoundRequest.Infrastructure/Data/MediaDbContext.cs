using MARS.Platform.Infrastructure.Postgres;
using MARS.SoundRequest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MARS.SoundRequest.Infrastructure.Data;

public class MediaDbContext(DbContextOptions<MediaDbContext> options) : DbContext(options)
{
    public DbSet<BaseTrackInfo> Tracks => Set<BaseTrackInfo>();
    public DbSet<QueueItem> QueueItems => Set<QueueItem>();
    public DbSet<PlayerState> PlayerStates => Set<PlayerState>();
    public DbSet<SoundRequestRootState> SoundRequestRootState => Set<SoundRequestRootState>();
    public DbSet<YouTubeCacheMedia> YouTubeCacheMedia => Set<YouTubeCacheMedia>();
    public DbSet<YouTubeCacheChunk> YouTubeCacheChunks => Set<YouTubeCacheChunk>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("media");

        modelBuilder.Entity<BaseTrackInfo>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TrackName).HasMaxLength(300);
            entity.Property(e => e.Url).IsRequired();
            entity.Property(e => e.MediaUrl).HasMaxLength(512);
            entity.Property(e => e.MediaKind).HasMaxLength(16);
            entity.Property(e => e.CacheStatus).HasMaxLength(16).HasDefaultValue("none");
            entity.HasQueryFilter(e => !e.IsDeleted);
        });

        modelBuilder.Entity<QueueItem>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity
                .HasOne(e => e.Track)
                .WithMany()
                .HasForeignKey(e => e.TrackId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.RequestedByTwitchId).HasMaxLength(50);
            entity.Property(e => e.RequestedByDisplayName).HasMaxLength(256);
        });

        modelBuilder.Entity<PlayerState>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Ignore(e => e.StateVersion);
            entity
                .HasOne(e => e.CurrentQueueItem)
                .WithMany()
                .HasForeignKey(e => e.CurrentQueueItemId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<SoundRequestRootState>(entity =>
        {
            entity.HasKey(e => e.Name);
        });

        modelBuilder.Entity<YouTubeCacheMedia>(entity =>
        {
            entity.ToTable("YouTubeCacheMedia");
            entity.HasKey(e => new { e.VideoId, e.Kind });
            entity.Property(e => e.VideoId).HasMaxLength(64).IsRequired();
            entity.Property(e => e.Kind).HasConversion<int>();
            entity.Property(e => e.Container).HasMaxLength(16);
            entity.Property(e => e.FormatId).HasMaxLength(64);
        });

        modelBuilder.Entity<YouTubeCacheChunk>(entity =>
        {
            entity.ToTable("YouTubeCacheChunks");
            entity.HasKey(e => new
            {
                e.VideoId,
                e.Kind,
                e.ChunkIndex,
            });
            entity.Property(e => e.VideoId).HasMaxLength(64).IsRequired();
            entity.Property(e => e.Kind).HasConversion<int>();
            entity.Property(e => e.Data).IsRequired();
            entity
                .HasOne<YouTubeCacheMedia>()
                .WithMany()
                .HasForeignKey(e => new { e.VideoId, e.Kind })
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>
    /// Приведение дат к UTC — общее правило репозитория: Npgsql отвергает
    /// <c>DateTime</c> с <c>Kind=Local</c>, а в коде сервисов полно
    /// <c>DateTime.Now</c>. Без этого любая запись в колонку
    /// <c>timestamp with time zone</c> падала бы на живом PostgreSQL.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.ConfigureUtcDates();
    }
}
