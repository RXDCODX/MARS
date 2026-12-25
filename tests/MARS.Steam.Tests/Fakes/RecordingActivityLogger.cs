using MARS.Shared.Kernel.Observability;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Запоминает бизнес-активности, записанные сервисом.</summary>
internal sealed class RecordingActivityLogger : IBusinessActivityLogger
{
    private readonly object _lock = new();
    private readonly List<BusinessActivity> _entries = [];

    public IReadOnlyList<BusinessActivity> Entries
    {
        get
        {
            lock (_lock)
            {
                return [.. _entries];
            }
        }
    }

    public void Log(BusinessActivity activity)
    {
        lock (_lock)
        {
            _entries.Add(activity);
        }
    }

    public void Log(BusinessActivity activity, Exception exception) => Log(activity);
}
