using MARS.Shared.Kernel.Observability;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class RecordingBusinessActivityLogger : IBusinessActivityLogger
{
    public List<BusinessActivity> Activities { get; } = [];

    public List<Exception> Exceptions { get; } = [];

    public void Log(BusinessActivity activity) => Activities.Add(activity);

    public void Log(BusinessActivity activity, Exception exception)
    {
        Activities.Add(activity);
        Exceptions.Add(exception);
    }
}
