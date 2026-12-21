namespace MARS.Commands.Application.Services.TekkenFrameData;

public sealed class TekkenRedisOptions
{
    private const string SectionName = "Redis";

    public string ConnectionString { get; set; } = "redis:6379";
    public int OperationTimeoutMs { get; set; } = 1500;
    public TimeSpan MetadataTtl { get; set; } = TimeSpan.FromHours(24);
    public TimeSpan ImageTtl { get; set; } = TimeSpan.FromDays(7);
}
