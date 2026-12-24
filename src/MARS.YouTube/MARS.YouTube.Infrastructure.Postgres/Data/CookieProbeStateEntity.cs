namespace MARS.YouTube.Infrastructure.Postgres.Data;

/// <summary>
/// Результат последней реальной живой проверки cookies провайдера.
/// </summary>
public sealed class CookieProbeStateEntity
{
    public string Provider { get; set; } = string.Empty;

    public DateTime ProbedAtUtc { get; set; }

    public string Source { get; set; } = string.Empty;

    public string Scope { get; set; } = string.Empty;

    public string Outcome { get; set; } = string.Empty;

    public string? Stage { get; set; }

    public string? FailedTarget { get; set; }

    public string? Message { get; set; }
}
