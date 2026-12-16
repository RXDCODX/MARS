using System.Text;
using MARS.Platform.Infrastructure.Postgres;
using MARS.Tekken.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MARS.Tekken.Infrastructure.Postgres.Data;

/// <summary>База MARS.Tekken: схема <c>tekken</c>.</summary>
public class TekkenDbContext(DbContextOptions<TekkenDbContext> options) : DbContext(options)
{
    public DbSet<TrackedTarget> Targets { get; set; } = null!;

    public DbSet<TrackerSettings> Settings { get; set; } = null!;

    public DbSet<TekkenConnectionState> Connections { get; set; } = null!;

    public DbSet<RankedBattle> RankedBattles { get; set; } = null!;

    public DbSet<RankPointChange> RankPointChanges { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("tekken");

        modelBuilder.Entity<TrackedTarget>(entity =>
        {
            entity.ToTable("tracked_targets");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).ValueGeneratedNever();
            entity.Property(item => item.PolarisId).HasMaxLength(32).IsRequired();
            entity.Property(item => item.DisplayTekkenId).HasMaxLength(32).IsRequired();
            entity.Property(item => item.PlayerName).HasMaxLength(256).IsRequired();
            entity.Property(item => item.PlatformLabel).HasMaxLength(64).IsRequired();
            entity.Property(item => item.SteamId64).HasMaxLength(32);
            entity.Property(item => item.SteamNickname).HasMaxLength(256);
            entity.Property(item => item.AvatarUrl).HasMaxLength(1024);
            entity.Property(item => item.MainCharaId).HasMaxLength(32);
            entity.Property(item => item.MainCharaName).HasMaxLength(128);
            entity.Property(item => item.MainCharaRankName).HasMaxLength(128);
            entity.Property(item => item.BaselineCharaId).HasMaxLength(32);
            entity.Property(item => item.LastError).HasMaxLength(1024);
        });

        modelBuilder.Entity<TrackerSettings>(entity =>
        {
            entity.ToTable("settings");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<TekkenConnectionState>(entity =>
        {
            entity.ToTable("connection_state");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).ValueGeneratedNever();
            entity.Property(item => item.BackendUserId).HasMaxLength(64);
            entity.Property(item => item.ProtectedSession).HasMaxLength(4096);
        });

        modelBuilder.Entity<RankedBattle>(entity =>
        {
            entity.ToTable("ranked_battles");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.BattleId).HasMaxLength(128).IsRequired();
            entity.Property(item => item.PolarisId).HasMaxLength(32).IsRequired();
            entity.Property(item => item.CharaId).HasMaxLength(32);
            entity.Property(item => item.OpponentPolarisId).HasMaxLength(32);
            entity.Property(item => item.OpponentName).HasMaxLength(256);
            entity.HasIndex(item => item.BattleId).IsUnique();
            entity.HasIndex(item => new { item.PolarisId, item.BattleAtUtc });
        });

        modelBuilder.Entity<RankPointChange>(entity =>
        {
            entity.ToTable("rank_point_changes");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.PolarisId).HasMaxLength(32).IsRequired();
            entity.Property(item => item.CharaId).HasMaxLength(32);
            entity.Property(item => item.BattleId).HasMaxLength(128);
            entity.Property(item => item.Kind).HasMaxLength(16).IsRequired();
            entity.HasIndex(item => new { item.PolarisId, item.ObservedAtUtc });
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
