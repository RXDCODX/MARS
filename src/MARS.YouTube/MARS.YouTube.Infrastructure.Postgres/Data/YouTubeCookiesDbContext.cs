using MARS.Platform.Infrastructure.Postgres;
using Microsoft.EntityFrameworkCore;

namespace MARS.YouTube.Infrastructure.Postgres.Data;

/// <summary>Собственная база MARS.YouTube: схема <c>youtube</c>.</summary>
public class YouTubeCookiesDbContext(DbContextOptions<YouTubeCookiesDbContext> options)
    : DbContext(options)
{
    public DbSet<YouTubeCookieEntity> CookieJars => Set<YouTubeCookieEntity>();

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
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.ConfigureUtcDates();
    }
}
