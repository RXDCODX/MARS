namespace MARS.YouTube.Infrastructure.Postgres.Data;

/// <summary>
/// Строка managed cookies провайдера. Хранится только шифротекст и метаданные.
/// </summary>
public sealed class YouTubeCookieEntity
{
    public string Provider { get; set; } = string.Empty;

    public string ProtectedPayload { get; set; } = string.Empty;

    public int Revision { get; set; }

    public int CookieCount { get; set; }

    public string DomainsSummary { get; set; } = string.Empty;

    public DateTime UpdatedAtUtc { get; set; }

    public DateTime? VerifiedAtUtc { get; set; }

    public string VerificationStatus { get; set; } = "never";

    public string? VerificationMessage { get; set; }
}
