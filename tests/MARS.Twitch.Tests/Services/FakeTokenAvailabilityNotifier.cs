using MARS.Twitch.Infrastructure.Services;

namespace MARS.Twitch.Tests.Services;

internal sealed class FakeTokenAvailabilityNotifier : ITokenAvailabilityNotifier
{
    public event Action? TokenAvailable;

    public int SubscriberCount => TokenAvailable?.GetInvocationList().Length ?? 0;

    public void Notify()
    {
        TokenAvailable?.Invoke();
    }
}
