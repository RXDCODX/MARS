namespace MARS.Discord.Tests.Services;

/// <summary>
/// Часы, которые двигаются только вручную: TTL кэша провайдера и время в
/// переменных шаблона проверяются без ожидания.
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 14, 9, 30, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => UtcNow;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
