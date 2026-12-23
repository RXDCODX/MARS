using MARS.Admin.Domain.Entities;
using MARS.Platform.Infrastructure.Postgres;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace MARS.Admin.Infrastructure.Postgres.Data;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class AdminDbContext : DbContext
{
    public AdminDbContext(DbContextOptions<AdminDbContext> options)
        : base(options) { }

    public DbSet<ServiceState> ServiceStates { get; set; } = null!;
    public DbSet<EnvironmentVariable> EnvironmentVariables { get; set; } = null!;
    public DbSet<RootState> RootState { get; set; } = null!;
    public DbSet<ConstantOverride> ConstantOverrides { get; set; } = null!;
    public DbSet<AdminSevenTvEmote> SevenTvEmotes { get; set; } = null!;
    public DbSet<AdminFollowerInfo> FollowerInfos { get; set; } = null!;
    public DbSet<AdminTwitchUser> TwitchUsers { get; set; } = null!;
    public DbSet<StreamArchiveConfig> StreamArchiveConfigs { get; set; } = null!;
    public DbSet<StreamArchiveFile> StreamArchiveFiles { get; set; } = null!;
    public DbSet<StreamArchiveFileChunk> StreamArchiveFileChunks { get; set; } = null!;
    public DbSet<EventLog> EventLogs { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema("admin");

        builder.Entity<EnvironmentVariable>().Property(e => e.Key).HasMaxLength(500);
        builder.Entity<RootState>().Property(e => e.Name).HasMaxLength(500);
        builder.Entity<ConstantOverride>().Property(e => e.Key).HasMaxLength(200);
        builder.Entity<ConstantOverride>().Property(e => e.Value).HasMaxLength(4000);

        builder
            .Entity<StreamArchiveFile>()
            .HasOne(f => f.Config)
            .WithMany()
            .HasForeignKey(f => f.ConfigId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .Entity<StreamArchiveFileChunk>()
            .HasOne(c => c.File)
            .WithMany(f => f.Chunks)
            .HasForeignKey(c => c.FileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .Entity<AdminFollowerInfo>()
            .HasOne(f => f.AdminTwitchUser)
            .WithMany()
            .HasForeignKey(f => f.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder
            .Properties<DateTimeOffset>()
            .HaveConversion<DateTimeOffsetConversion>();

        configurationBuilder.ConfigureUtcDates();
    }

    public sealed class DateTimeOffsetConversion()
        : ValueConverter<DateTimeOffset, DateTimeOffset>(
            offset => offset.Offset != TimeSpan.Zero ? offset.ToOffset(TimeSpan.Zero) : offset,
            v => v.ToLocalTime()
        );
}
