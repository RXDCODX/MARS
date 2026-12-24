using MARS.Platform.Infrastructure.Postgres;
using Microsoft.EntityFrameworkCore;

namespace MARS.YouTube.Infrastructure.Postgres.Data;

/// <summary>Собственная база MARS.YouTube: схема <c>youtube</c>.</summary>
public class YouTubeCookiesDbContext(DbContextOptions<YouTubeCookiesDbContext> options)
    : DbContext(options)
{
    public DbSet<YouTubeCookieEntity> CookieJars => Set<YouTubeCookieEntity>();

    public DbSet<UserscriptRevisionEntity> UserscriptRevisions => Set<UserscriptRevisionEntity>();

    public DbSet<CookieEventEntity> CookieEvents => Set<CookieEventEntity>();

    public DbSet<CookieProbeTargetEntity> ProbeTargets => Set<CookieProbeTargetEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("youtube");

        var entity = modelBuilder.Entity<YouTubeCookieEntity>();
        entity.ToTable("cookie_jars");
        entity.HasKey(item => item.Provider);
        entity.Property(item => item.Provider).HasMaxLength(32).IsRequired();
        entity.Property(item => item.ProtectedPayload).IsRequired();
        entity.Property(item => item.Revision).IsConcurrencyToken();
        entity.Property(item => item.CookieCount).IsRequired();
        entity.Property(item => item.DomainsSummary).HasMaxLength(2000).IsRequired();
        entity.Property(item => item.UpdatedAtUtc).IsRequired();
        entity.Property(item => item.VerifiedAtUtc);
        entity.Property(item => item.VerificationStatus).HasMaxLength(32).IsRequired();
        entity.Property(item => item.VerificationMessage).HasMaxLength(1000);

        var userscript = modelBuilder.Entity<UserscriptRevisionEntity>();
        userscript.ToTable("userscript_revisions");
        userscript.HasKey(item => item.Revision);
        userscript.Property(item => item.Revision).HasColumnName("revision").ValueGeneratedOnAdd();
        userscript
            .Property(item => item.Content)
            .HasColumnName("content")
            .HasColumnType("text")
            .IsRequired();
        userscript.Property(item => item.SizeBytes).HasColumnName("size_bytes").IsRequired();
        userscript.Property(item => item.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        userscript
            .Property(item => item.IsPinned)
            .HasColumnName("is_pinned")
            .HasDefaultValue(false)
            .IsRequired();

        var cookieEvent = modelBuilder.Entity<CookieEventEntity>();
        cookieEvent.ToTable("cookie_events");
        cookieEvent.HasKey(item => item.Id);
        cookieEvent.Property(item => item.Id).HasColumnName("id").ValueGeneratedOnAdd();
        cookieEvent
            .Property(item => item.OccurredAtUtc)
            .HasColumnName("occurred_at_utc")
            .IsRequired();
        cookieEvent.Property(item => item.Provider).HasColumnName("provider").HasMaxLength(32);
        cookieEvent
            .Property(item => item.Source)
            .HasColumnName("source")
            .HasMaxLength(32)
            .IsRequired();
        cookieEvent
            .Property(item => item.Action)
            .HasColumnName("action")
            .HasMaxLength(64)
            .IsRequired();
        cookieEvent
            .Property(item => item.Outcome)
            .HasColumnName("outcome")
            .HasMaxLength(64)
            .IsRequired();
        cookieEvent
            .Property(item => item.Level)
            .HasColumnName("level")
            .HasMaxLength(16)
            .IsRequired();
        cookieEvent
            .Property(item => item.Message)
            .HasColumnName("message")
            .HasColumnType("text")
            .IsRequired();
        cookieEvent.Property(item => item.DurationMs).HasColumnName("duration_ms");
        cookieEvent.Property(item => item.Revision).HasColumnName("revision");
        cookieEvent
            .HasIndex(item => item.OccurredAtUtc)
            .IsDescending()
            .HasDatabaseName("ix_cookie_events_occurred_at_utc");
        cookieEvent.HasIndex(item => item.Provider).HasDatabaseName("ix_cookie_events_provider");

        var probeTarget = modelBuilder.Entity<CookieProbeTargetEntity>();
        probeTarget.ToTable("cookie_probe_targets");
        probeTarget.HasKey(item => new { item.Provider, item.Target });
        probeTarget
            .Property(item => item.Provider)
            .HasColumnName("provider")
            .HasMaxLength(32)
            .IsRequired();
        probeTarget
            .Property(item => item.Target)
            .HasColumnName("target")
            .HasMaxLength(1024)
            .IsRequired();
        probeTarget.Property(item => item.FailureCount).HasColumnName("failure_count").IsRequired();
        probeTarget
            .Property(item => item.FirstFailedAtUtc)
            .HasColumnName("first_failed_at_utc")
            .IsRequired();
        probeTarget
            .Property(item => item.LastFailedAtUtc)
            .HasColumnName("last_failed_at_utc")
            .IsRequired();
        probeTarget.Property(item => item.LastCheckedAtUtc).HasColumnName("last_checked_at_utc");
        probeTarget
            .HasIndex(item => new { item.Provider, item.LastCheckedAtUtc })
            .HasDatabaseName("ix_cookie_probe_targets_provider_last_checked_at_utc");
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.ConfigureUtcDates();
    }
}
