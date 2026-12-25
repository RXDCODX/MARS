using MARS.Shared.Kernel.Observability;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Запоминает бизнес-активности, записанные сервисом.</summary>
internal sealed class RecordingActivityLogger : IBusinessActivityLogger
{
    private readonly object _lock = new();

    public List<BusinessActivity> Entries { get; } = [];

    public void Log(BusinessActivity activity)
    {
        lock (_lock)
        {
            Entries.Add(activity);
        }
    }

    public void Log(BusinessActivity activity, Exception exception) => Log(activity);

    public BusinessActivity[] Snapshot()
    {
        lock (_lock)
        {
            return [.. Entries];
        }
    }
}
