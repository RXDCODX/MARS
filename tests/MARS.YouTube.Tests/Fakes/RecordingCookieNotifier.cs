using MARS.YouTube.Application.Cookies;
using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class RecordingCookieNotifier : ICookieNotifier
{
    public List<(CookieProvider Provider, string Outcome, string? Message)> Calls { get; } = [];

    public bool Throw { get; set; }

    public Task HandleOutcomeAsync(
        CookieProvider provider,
        string outcome,
        string? message,
        CancellationToken cancellationToken
    )
    {
        Calls.Add((provider, outcome, message));

        if (Throw)
        {
            throw new InvalidOperationException("notifier down");
        }

        return Task.CompletedTask;
    }
}
