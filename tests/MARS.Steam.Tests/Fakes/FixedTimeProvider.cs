namespace MARS.Steam.Tests.Fakes;

/// <summary>Время, которое тест двигает сам.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
