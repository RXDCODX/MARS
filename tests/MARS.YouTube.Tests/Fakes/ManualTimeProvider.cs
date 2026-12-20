namespace MARS.YouTube.Tests.Fakes;

internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public void Advance(TimeSpan delta) => _now = _now.Add(delta);

    public override DateTimeOffset GetUtcNow() => _now;
}
