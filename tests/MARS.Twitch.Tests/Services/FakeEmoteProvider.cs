using MARS.Twitch.Infrastructure.Services.Emotes;

namespace MARS.Twitch.Tests.Services;

internal sealed class FakeEmoteProvider(string provider, Func<IReadOnlyList<ProviderEmote>> fetch)
    : IEmoteProviderClient
{
    public int FetchCount { get; private set; }
    public string Provider => provider;

    public Task<IReadOnlyList<ProviderEmote>> FetchAsync(CancellationToken cancellationToken)
    {
        FetchCount++;
        return Task.FromResult(fetch());
    }
}
