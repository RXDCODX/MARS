using MARS.Settings.Application;
using MARS.Settings.Domain;
using MARS.Shared.Kernel.Observability;
using MARS.Shared.Kernel.Text;

namespace MARS.Settings.Tests;

/// <summary>Заглушка журнала бизнес-активностей: считает записи, никуда не ходит.</summary>
internal sealed class RecordingActivityLogger : IBusinessActivityLogger
{
    public List<BusinessActivity> Activities { get; } = [];

    public void Log(BusinessActivity activity) => Activities.Add(activity);

    public void Log(BusinessActivity activity, Exception exception) =>
        Activities.Add(
            activity with
            {
                Metadata = new Dictionary<string, string?> { ["error"] = exception.Message },
            }
        );
}
