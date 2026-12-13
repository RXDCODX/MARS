using MARS.Settings.Application;
using MARS.Settings.Domain;
using MARS.Shared.Kernel.Observability;
using MARS.Shared.Kernel.Text;

namespace MARS.Settings.Tests;

/// <summary>Время, которое не идёт само: тест сдвигает его вручную.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
