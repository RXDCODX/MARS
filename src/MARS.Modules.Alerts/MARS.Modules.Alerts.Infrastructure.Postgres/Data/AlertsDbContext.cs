using MARS.Modules.Alerts.Infrastructure.Postgres.Entities;
using MARS.Platform.Infrastructure.Postgres;
using Microsoft.EntityFrameworkCore;

namespace MARS.Modules.Alerts.Infrastructure.Postgres.Data;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed class AlertsDbContext(DbContextOptions<AlertsDbContext> options) : DbContext(options)
{
    /// <summary>
    /// Настройка раскладки ADHD-экрана. Конвейера публикации видео здесь нет:
    /// он живёт в MARS.Videos365 вместе с собственной базой.
    /// </summary>
    public DbSet<AdhdLayoutConfig> AdhdLayoutConfig => Set<AdhdLayoutConfig>();

    /// <summary>Настройки голосовой активации алертов.</summary>
    public DbSet<VoiceActivationSettings> VoiceActivationSettings => Set<VoiceActivationSettings>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasDefaultSchema("alerts");

        builder.Entity<AdhdLayoutConfig>(entity =>
        {
            entity.ToTable("AdhdLayoutConfig");

            // Настройка одна на весь сервис, поэтому ключ задаётся явно, а не
            // генерируется: иначе появилась бы вторая строка с Id = 1 и
            // расхождением по составу виджетов.
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("now()");
        });

        builder.Entity<VoiceActivationSettings>(entity =>
        {
            entity.ToTable("VoiceActivationSettings");

            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.IsPaused).HasDefaultValue(false);
            entity.Property(e => e.GlobalCooldownSeconds).HasDefaultValue(5);
            entity.Property(e => e.PerAlertCooldownSeconds).HasDefaultValue(30);
            entity.Property(e => e.TranscriptWindowWords).HasDefaultValue(20);
            entity.Property(e => e.UpdatedAtUtc).HasDefaultValueSql("now()");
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
