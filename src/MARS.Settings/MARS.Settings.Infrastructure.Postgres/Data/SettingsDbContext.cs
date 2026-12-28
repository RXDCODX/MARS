using MARS.Platform.Infrastructure.Postgres;
using MARS.Settings.Domain;
using MARS.Shared.Constants.Settings;
using Microsoft.EntityFrameworkCore;

namespace MARS.Settings.Infrastructure.Postgres.Data;

/// <summary>Собственная база <c>MARS.Settings</c>: схема <c>settings</c>.</summary>
public class SettingsDbContext(DbContextOptions<SettingsDbContext> options) : DbContext(options)
{
    public DbSet<LinkRule> LinkRules { get; set; } = null!;

    public DbSet<LinkRuleChat> LinkRuleChats { get; set; } = null!;

    public DbSet<LinkRuleGlobalState> LinkRuleGlobalStates { get; set; } = null!;

    public DbSet<DiscordHealthCheckSetting> DiscordHealthCheckSettings { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("settings");

        var rule = modelBuilder.Entity<LinkRule>();
        rule.Property(item => item.Name).IsRequired().HasMaxLength(200);
        rule.Property(item => item.Pattern).IsRequired().HasMaxLength(2000);
        rule.Property(item => item.Replacement).IsRequired().HasMaxLength(2000);
        rule.HasMany(item => item.Chats)
            .WithOne(chat => chat.Rule)
            .HasForeignKey(chat => chat.RuleId)
            .OnDelete(DeleteBehavior.Cascade);

        var chat = modelBuilder.Entity<LinkRuleChat>();
        chat.Property(item => item.ExternalId).IsRequired().HasMaxLength(64);
        chat.Property(item => item.Title).IsRequired().HasMaxLength(200);

        var state = modelBuilder.Entity<LinkRuleGlobalState>();
        state.Property(item => item.Id).ValueGeneratedNever();
        // Строка одна и существует с первого запуска: без неё «включено» — это
        // отсутствие записи, а не состояние, которое можно изменить.
        state.HasData(
            new LinkRuleGlobalState
            {
                Id = LinkRuleGlobalStateConstants.SingletonId,
                IsEnabled = true,
                UpdatedAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            }
        );

        var discordHealthCheck = modelBuilder.Entity<DiscordHealthCheckSetting>();
        discordHealthCheck.Property(item => item.Id).ValueGeneratedNever();
        discordHealthCheck.HasData(
            new DiscordHealthCheckSetting
            {
                Id = DiscordHealthCheckSettingConstants.SingletonId,
                HealthCheckChannelId = null,
                UpdatedAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            }
        );
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.ConfigureUtcDates();
    }
}
