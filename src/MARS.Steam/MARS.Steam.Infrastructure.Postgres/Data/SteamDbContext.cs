using System.Text;
using MARS.Platform.Infrastructure.Postgres;
using MARS.Steam.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MARS.Steam.Infrastructure.Postgres.Data;

/// <summary>
/// База сервиса: схема <c>steam</c>, таблицы и колонки в snake_case.
/// </summary>
/// <remarks>
/// Имена колонок приводятся к snake_case обходом модели, а не атрибутами на
/// каждом свойстве: иначе одна забытая колонка выпадала бы из общего стиля и
/// её замечали бы только в SQL-клиенте.
/// </remarks>
public class SteamDbContext(DbContextOptions<SteamDbContext> options) : DbContext(options)
{
    public DbSet<SteamAccount> Accounts { get; set; } = null!;

    public DbSet<SteamStreamer> Streamers { get; set; } = null!;

    public DbSet<SteamTarget> Targets { get; set; } = null!;

    public DbSet<SteamAppName> AppNames { get; set; } = null!;

    public DbSet<SteamServiceSettings> ServiceSettings { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("steam");

        modelBuilder.Entity<SteamAccount>(entity =>
        {
            entity.ToTable("steam_accounts");
            entity.HasKey(account => account.Id);
            entity.Property(account => account.SteamId64).HasMaxLength(20);
            entity.Property(account => account.AccountName).HasMaxLength(128);
            entity.Property(account => account.LastError).HasMaxLength(1024);
        });

        modelBuilder.Entity<SteamStreamer>(entity =>
        {
            entity.ToTable("steam_streamers");
            entity.HasKey(streamer => streamer.Id);
            entity.Property(streamer => streamer.TwitchLogin).HasMaxLength(128).IsRequired();
            entity.Property(streamer => streamer.TwitchId).HasMaxLength(64);
            entity.Property(streamer => streamer.DiscordGuildId).HasMaxLength(64);
            entity.Property(streamer => streamer.DiscordChannelId).HasMaxLength(64);
            entity.HasIndex(streamer => streamer.TwitchLogin).IsUnique();
        });

        modelBuilder.Entity<SteamTarget>(entity =>
        {
            entity.ToTable("steam_targets");
            entity.HasKey(target => target.Id);
            entity.Property(target => target.SteamId64).HasMaxLength(20).IsRequired();
            entity.Property(target => target.DiscordUserId).HasMaxLength(64);
            entity.Property(target => target.LastLobbyId).HasMaxLength(32);
            entity.Property(target => target.LastDestination).HasMaxLength(160);
            entity
                .HasOne(target => target.Streamer)
                .WithMany(streamer => streamer.Targets)
                .HasForeignKey(target => target.StreamerId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(target => new { target.StreamerId, target.SteamId64 }).IsUnique();
        });

        modelBuilder.Entity<SteamAppName>(entity =>
        {
            entity.ToTable("steam_app_names");
            entity.HasKey(appName => appName.AppId);
            // appid приходит из Steam, а не из последовательности: колонка не
            // должна быть identity, иначе явная вставка зависела бы от режима
            // генерации.
            entity.Property(appName => appName.AppId).ValueGeneratedNever();
            entity.Property(appName => appName.Name).HasMaxLength(512).IsRequired();
        });

        modelBuilder.Entity<SteamServiceSettings>(entity =>
        {
            entity.ToTable("steam_service_settings");
            entity.HasKey(settings => settings.Id);
            // Единственная строка с Id=1: значение задаётся явно, не identity.
            entity.Property(settings => settings.Id).ValueGeneratedNever();
        });

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            entityType.SetTableName(ToSnakeCase(entityType.GetTableName()!));

            foreach (var property in entityType.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.Name));
            }
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.ConfigureUtcDates();
    }

    private static string ToSnakeCase(string name)
    {
        var builder = new StringBuilder(name.Length + 8);

        for (var index = 0; index < name.Length; index++)
        {
            var current = name[index];

            if (char.IsUpper(current))
            {
                var startsNewWord =
                    index > 0
                    && (
                        !char.IsUpper(name[index - 1])
                        || (index + 1 < name.Length && !char.IsUpper(name[index + 1]))
                    );

                if (startsNewWord)
                {
                    builder.Append('_');
                }

                builder.Append(char.ToLowerInvariant(current));
            }
            else
            {
                builder.Append(current);
            }
        }

        return builder.ToString();
    }
}
