using MARS.Platform.Infrastructure.Postgres;
using MARS.Shared.Constants.Twitch;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Services.Subs;
using Microsoft.EntityFrameworkCore;

namespace MARS.Twitch.Infrastructure.Data;

public class TwitchDbContext(DbContextOptions<TwitchDbContext> options) : DbContext(options)
{
    public DbSet<TwitchUserEntity> TwitchUsers { get; set; } = null!;
    public DbSet<TokenInfo> TwitchToken { get; set; } = null!;
    public DbSet<ChannelRewardRecord> ChannelRewards { get; set; } = null!;
    public DbSet<AutoMessage> AutoMessages { get; set; } = null!;
    public DbSet<FollowerInfo> FollowersEntitys { get; set; } = null!;
    public DbSet<TwitchLeaderboardUser> TwitchLeaderboardUsers { get; set; } = null!;
    public DbSet<HelloVideosUsers> HelloVideosUsers { get; set; } = null!;
    public DbSet<TwitchRootState> TwitchRootState { get; set; } = null!;
    public DbSet<SevenTvEmote> SevenTvEmotes { get; set; } = null!;
    public DbSet<ChatEmote> Emotes { get; set; } = null!;
    public DbSet<EmoteProviderState> EmoteProviderStates { get; set; } = null!;
    public DbSet<VoiceClipSettings> VoiceClipSettings { get; set; } = null!;
    public DbSet<VoiceClipHistoryEntry> VoiceClipHistoryEntries { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder
            .Entity<ChannelRewardRecord>()
            .HasIndex(e => e.RewardCode)
            .IsUnique()
            .HasFilter("\"RewardCode\" IS NOT NULL");

        modelBuilder
            .Entity<ChannelRewardRecord>()
            .HasIndex(e => e.TwitchRewardId)
            .IsUnique()
            .HasFilter("\"TwitchRewardId\" IS NOT NULL");

        modelBuilder
            .Entity<ChannelRewardRecord>()
            .HasIndex(e => new { e.Cost, e.NormalizedEmoji })
            .IsUnique()
            .HasFilter("\"NormalizedEmoji\" IS NOT NULL");

        modelBuilder.Entity<TokenInfo>().HasIndex(e => e.AccountKind).IsUnique();

        modelBuilder.HasDefaultSchema("twitch");

        // FollowerInfo -> TwitchUserEntity (one-to-one)
        modelBuilder
            .Entity<FollowerInfo>()
            .HasOne(fi => fi.TwitchUser)
            .WithOne()
            .HasForeignKey<FollowerInfo>(fi => fi.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // TwitchLeaderboardUser -> TwitchUserEntity
        modelBuilder
            .Entity<TwitchLeaderboardUser>()
            .HasOne(tlu => tlu.TwitchUser)
            .WithMany()
            .HasForeignKey(tlu => tlu.TwitchId)
            .OnDelete(DeleteBehavior.Restrict);

        // HelloVideosUsers -> TwitchUserEntity
        modelBuilder
            .Entity<HelloVideosUsers>()
            .HasOne(hvu => hvu.TwitchUser)
            .WithMany()
            .HasForeignKey(hvu => hvu.TwitchId)
            .OnDelete(DeleteBehavior.Restrict);

        // Один зритель — одна строка hello-video. Раньше индекс был
        // неуникальным, и дубль TwitchId нельзя было отличить от намеренной
        // записи; воркер всё равно ищет по этому ключу одну строку.
        modelBuilder.Entity<HelloVideosUsers>().HasIndex(e => e.TwitchId).IsUnique();

        modelBuilder
            .Entity<ChatEmote>()
            .HasKey(e => new
            {
                e.Provider,
                e.Scope,
                e.EmoteId,
            });
        modelBuilder.Entity<ChatEmote>().HasIndex(e => new { e.Provider, e.Name });

        modelBuilder.Entity<VoiceClipSettings>(entity =>
        {
            entity.ToTable("VoiceClipSettings");
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Phrases).HasColumnType("text[]").IsRequired();
            entity.Property(e => e.Language).HasMaxLength(2).IsRequired();
            entity.Property(e => e.NotifyTwitchChat).HasDefaultValue(false);
            entity.Property(e => e.NotifyTelegram).HasDefaultValue(false);
            entity
                .Property(e => e.TwitchNotificationTemplate)
                .HasColumnType("text")
                .HasDefaultValue(VoiceClipConstants.DefaultTwitchNotificationTemplate)
                .IsRequired();
            entity
                .Property(e => e.TelegramNotificationTemplate)
                .HasColumnType("text")
                .HasDefaultValue(VoiceClipConstants.DefaultTelegramNotificationTemplate)
                .IsRequired();
        });

        modelBuilder.Entity<VoiceClipHistoryEntry>(entity =>
        {
            entity.ToTable("VoiceClipHistoryEntries");
            entity.Property(e => e.Phrase).IsRequired();
            entity.Property(e => e.Source).HasMaxLength(16).IsRequired();
            entity.Property(e => e.Status).HasMaxLength(16).IsRequired();
            entity.Property(e => e.TwitchClipId).HasMaxLength(64);
            entity.Property(e => e.EditUrl).HasMaxLength(1000);
            entity.Property(e => e.ClipUrl).HasMaxLength(1000);
            entity.Property(e => e.Error).HasMaxLength(1000);
            entity.HasIndex(e => e.CreatedAtUtc);
            entity.HasIndex(e => new { e.NotificationProcessedAtUtc, e.CreatedAtUtc });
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
