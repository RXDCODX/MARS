namespace MARS.Twitch.Infrastructure.Services.Emotes;

internal interface IEmoteProviderClient
{
    string Provider { get; }

    Task<IReadOnlyList<ProviderEmote>> FetchAsync(CancellationToken cancellationToken);
}
