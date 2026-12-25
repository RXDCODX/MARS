using MARS.Discord.Infrastructure.Services.Gateway;

namespace MARS.Discord.Tests.Services;

internal sealed class FakeDiscordGatewayClientFactory(Func<FakeDiscordGatewayClient>? create = null)
    : IDiscordGatewayClientFactory
{
    private readonly Lock _lock = new();
    private readonly List<FakeDiscordGatewayClient> _created = [];

    public IReadOnlyList<FakeDiscordGatewayClient> Created
    {
        get
        {
            lock (_lock)
            {
                return [.. _created];
            }
        }
    }

    public Func<FakeDiscordGatewayClient> CreateClient { get; set; } =
        create ?? (() => new FakeDiscordGatewayClient());

    public IDiscordGatewayClient Create()
    {
        var client = CreateClient();
        lock (_lock)
        {
            _created.Add(client);
        }
        return client;
    }
}
