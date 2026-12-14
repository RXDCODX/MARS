using MARS.Shared.Kernel.Observability;

namespace MARS.Steam.Tests.Fakes;

/// <summary>Запоминает бизнес-активности, записанные сервисом.</summary>
internal sealed class RecordingActivityLogger : IBusinessActivityLogger
{
    public List<BusinessActivity> Entries { get; } = [];

    public void Log(BusinessActivity activity) => Entries.Add(activity);

    public void Log(BusinessActivity activity, Exception exception) => Entries.Add(activity);
}
