namespace MARS.YouTube.Infrastructure.Postgres.Data;

/// <summary>
/// Запись журнала событий cookies (без содержимого и значений cookies).
/// </summary>
public sealed class CookieEventEntity
{
    public long Id { get; set; }

    public DateTime OccurredAtUtc { get; set; }

    public string? Provider { get; set; }

    public string Source { get; set; } = string.Empty;

    public string Action { get; set; } = string.Empty;

    public string Outcome { get; set; } = string.Empty;

    public string Level { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public int? DurationMs { get; set; }

    public int? Revision { get; set; }
}
