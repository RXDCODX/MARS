using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class FakeCookieNotificationSender : ICookieNotificationSender
{
    public List<(IReadOnlyList<long> ChatIds, string Text)> Calls { get; } = [];

    public bool Result { get; set; } = true;

    public Exception? Exception { get; set; }

    public Task<bool> SendAsync(
        IReadOnlyList<long> chatIds,
        string text,
        CancellationToken cancellationToken
    )
    {
        if (Exception is not null)
        {
            return Task.FromException<bool>(Exception);
        }

        Calls.Add((chatIds.ToList(), text));

        return Task.FromResult(Result);
    }
}
