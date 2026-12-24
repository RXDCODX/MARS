using System.Diagnostics.CodeAnalysis;
using MARS.Commands.Domain.Entities;
using MARS.Commands.Domain.Enums;
using MARS.Platform.Infrastructure.Postgres;
using Microsoft.EntityFrameworkCore;

namespace MARS.Commands.Infrastructure.Postgres.Data;

[ExcludeFromCodeCoverage]
public class CommandsDbContext : DbContext
{
    public CommandsDbContext(DbContextOptions<CommandsDbContext> options)
        : base(options) { }

    public DbSet<CommandExecution> CommandExecutions { get; set; } = null!;

    public DbSet<CommandOutboxMessage> CommandOutboxMessages { get; set; } = null!;

    public DbSet<TekkenCharacter> TekkenCharacters { get; set; } = null!;

    public DbSet<TekkenMove> TekkenMoves { get; set; } = null!;

    public DbSet<TekkenCharacterAlias> TekkenCharacterAliases { get; set; } = null!;

    public DbSet<TekkenCharacterImage> TekkenCharacterImages { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("commands");

        modelBuilder.Entity<CommandExecution>(entity =>
        {
            entity.ToTable("CommandExecutions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestId).IsRequired().HasMaxLength(256);
            entity.HasIndex(x => x.RequestId).IsUnique();
            entity.Property(x => x.Platform).IsRequired().HasMaxLength(64);
            entity.Property(x => x.CommandName).IsRequired().HasMaxLength(128);
            entity.Property(x => x.CallerId).IsRequired().HasMaxLength(256);
            entity.Property(x => x.CallerDisplayName).HasMaxLength(256);
            entity.Property(x => x.CallerUserName).HasMaxLength(256);
            entity.Property(x => x.ReplyTo).HasMaxLength(256);
            entity.Property(x => x.SourceMessageId).HasMaxLength(128);
            entity.Property(x => x.InteractionCorrelationId).HasMaxLength(128);
            entity.Property(x => x.InputHash).IsRequired().HasMaxLength(128);
            entity.Property(x => x.Status).IsRequired();
            entity.Property(x => x.ErrorCode).HasMaxLength(128);
            entity.Property(x => x.FailureReason).HasMaxLength(2048);
            entity.Property(x => x.JobId).HasMaxLength(128);
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasIndex(x => new { x.Status, x.AcceptedAtUtc });
        });

        modelBuilder.Entity<CommandOutboxMessage>(entity =>
        {
            entity.ToTable("CommandOutboxMessages");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Payload).IsRequired();
            entity.Property(x => x.Status).IsRequired();
            entity.Property(x => x.Error).HasMaxLength(2048);
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasIndex(x => new { x.ExecutionId, x.MessageType }).IsUnique();
            entity.HasIndex(x => new { x.Status, x.NextAttemptAtUtc });
            entity
                .HasOne<CommandExecution>()
                .WithMany()
                .HasForeignKey(x => x.ExecutionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TekkenCharacter>(entity =>
        {
            entity.ToTable("TekkenCharacters");
            entity.HasKey(x => x.Slug);
            entity.Property(x => x.Slug).IsRequired().HasMaxLength(64);
            entity.Property(x => x.Name).IsRequired().HasMaxLength(128);
            entity.Property(x => x.PageUrl).HasMaxLength(512);
            entity.Property(x => x.ImageUrl).HasMaxLength(512);
            entity.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<TekkenMove>(entity =>
        {
            entity.ToTable("TekkenMoves");
            entity.HasKey(x => new { x.CharacterSlug, x.Command });
            entity.Property(x => x.CharacterSlug).IsRequired().HasMaxLength(64);
            entity.Property(x => x.Command).IsRequired().HasMaxLength(128);
            entity.Property(x => x.Name).HasMaxLength(256);
            entity.Property(x => x.HitLevel).HasMaxLength(64);
            entity.Property(x => x.Damage).HasMaxLength(128);
            entity.Property(x => x.StartUpFrame).HasMaxLength(128);
            entity.Property(x => x.BlockFrame).HasMaxLength(128);
            entity.Property(x => x.HitFrame).HasMaxLength(128);
            entity.Property(x => x.CounterHitFrame).HasMaxLength(128);
            entity.Property(x => x.Recovery).HasMaxLength(128);
            entity.Property(x => x.VideoUrl).HasMaxLength(1024);
            entity.Property(x => x.StanceCode).HasMaxLength(16);
            entity.Property(x => x.StanceName).HasMaxLength(128);
            entity
                .HasOne(x => x.Character)
                .WithMany(x => x.Moves)
                .HasForeignKey(x => x.CharacterSlug)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TekkenCharacterAlias>(entity =>
        {
            entity.ToTable("TekkenCharacterAliases");
            entity.HasKey(x => new { x.CharacterSlug, x.Alias });
            entity.Property(x => x.CharacterSlug).IsRequired().HasMaxLength(64);
            entity.Property(x => x.Alias).IsRequired().HasMaxLength(64);
            entity.HasIndex(x => x.Alias).IsUnique();
        });

        modelBuilder.Entity<TekkenCharacterImage>(entity =>
        {
            entity.ToTable("TekkenCharacterImages");
            entity.HasKey(x => x.CharacterSlug);
            entity.Property(x => x.CharacterSlug).IsRequired().HasMaxLength(64);
            entity.Property(x => x.Bytes).IsRequired();
            entity.Property(x => x.ContentType).IsRequired().HasMaxLength(64);
            entity.Property(x => x.SourceUrl).IsRequired().HasMaxLength(512);
            entity.Property(x => x.ETag).IsRequired().HasMaxLength(128);
            entity
                .HasOne(x => x.Character)
                .WithOne()
                .HasForeignKey<TekkenCharacterImage>(x => x.CharacterSlug)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.ConfigureUtcDates();
    }
}
