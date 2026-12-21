using MARS.YouTube.Application.Ports;

namespace MARS.YouTube.Integration.Tests;

internal sealed class StubNotificationSender : ICookieNotificationSender
{
    private readonly Lock _lock = new();
    private readonly List<(IReadOnlyList<long> ChatIds, string Text)> _messages = [];

    public IReadOnlyList<(IReadOnlyList<long> ChatIds, string Text)> Messages
    {
        get
        {
            lock (_lock)
            {
                return _messages.ToList();
            }
        }
    }

    public bool Delivered { get; set; } = true;

    public bool Throw { get; set; }

    public Task<bool> SendAsync(
        IReadOnlyList<long> chatIds,
        string text,
        CancellationToken cancellationToken
    )
    {
        if (Throw)
        {
            throw new InvalidOperationException("telegram stub failure");
        }

        lock (_lock)
        {
            _messages.Add((chatIds.ToList(), text));
        }

        return Task.FromResult(Delivered);
    }
}
