using MARS.Platform.Infrastructure.Postgres;
using MARS.Telegram.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace MARS.Telegram.Infrastructure.Postgres.Data;

public class ChatDbContext : DbContext
{
    public ChatDbContext(DbContextOptions<ChatDbContext> options)
        : base(options) { }

    public DbSet<TelegramUser> TelegramUsers { get; set; } = null!;
    public DbSet<WTelegramSession> WTelegramSessions { get; set; } = null!;
    public DbSet<ChannelProcessingState> ChannelProcessingStates { get; set; } = null!;
    public DbSet<GooglePhotosAuthState> GooglePhotosAuthState { get; set; } = null!;
    public DbSet<TelegramBotState> TelegramBotState { get; set; } = null!;
    public DbSet<TelegramConstantOverrideBackfill> ConstantOverrideBackfill { get; set; } = null!;

    public DbSet<TelegramChatReadState> TelegramChatReadStates { get; set; } = null!;

    public DbSet<TelegramPeer> TelegramPeers { get; set; } = null!;

    /// <summary>
    /// Правила автоматической публикации изображений и их расписание.
    /// Перенесены из монолита вместе с данными; кода автопостинга в новом
    /// репозитории пока нет (см. <see cref="BooruAutoPostConfig"/>).
    /// </summary>
    public DbSet<BooruAutoPostConfig> BooruAutoPostConfigs { get; set; } = null!;
    public DbSet<BooruScheduledPost> BooruScheduledPosts { get; set; } = null!;

    /// <summary>
    /// Отметки о публикации изображений: по ним автопостинг не публикует
    /// одно и то же изображение в один и тот же канал повторно.
    /// </summary>
    public DbSet<PostedImageRecord> PostedImageRecords { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("chat");

        modelBuilder.Entity<BooruAutoPostConfig>(entity =>
        {
            entity.ToTable("BooruAutoPostConfigs");

            // В монолите тип varchar(64). Ограничение отдаётся базе, а не
            // только аннотации: иначе слишком длинный идентификатор канала
            // молча обрезался бы уже в хранилище.
            entity.Property(e => e.DiscordChannelId).HasMaxLength(64);
        });

        modelBuilder.Entity<BooruScheduledPost>(entity =>
        {
            entity.ToTable("BooruScheduledPosts");

            entity.HasIndex(e => e.ConfigId);

            entity
                .HasOne(e => e.Config)
                .WithMany()
                .HasForeignKey(e => e.ConfigId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Одиночные строки технического состояния: Id задаётся кодом (=1), а не
        // генерируется базой, иначе вторая вставка получила бы Id = 2.
        modelBuilder.Entity<GooglePhotosAuthState>(entity =>
        {
            entity.ToTable("GooglePhotosAuthState");
            entity.Property(e => e.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<TelegramBotState>(entity =>
        {
            entity.ToTable("TelegramBotState");
            entity.Property(e => e.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<TelegramConstantOverrideBackfill>(entity =>
        {
            entity.ToTable("ConstantOverrideBackfill", "chat");
            entity.HasKey(e => e.Key);
        });

        modelBuilder.Entity<PostedImageRecord>(entity =>
        {
            entity.ToTable("PostedImageRecords");

            // Уникальный индекс, а не только проверка в коде: планировщик
            // работает по расписанию, и две отметки об одном изображении в одном
            // канале означали бы две публикации вместо одной.
            entity
                .HasIndex(e => new
                {
                    e.Source,
                    e.ImageId,
                    e.DiscordChannelId,
                })
                .IsUnique();
        });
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
