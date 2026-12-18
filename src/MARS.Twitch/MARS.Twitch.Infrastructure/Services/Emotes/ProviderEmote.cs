namespace MARS.Twitch.Infrastructure.Services.Emotes;

internal sealed record ProviderEmote(
    string Provider,
    string Scope,
    string EmoteId,
    string Name,
    int Flags,
    bool Animated,
    bool ZeroWidth,
    int? Width,
    int? Height,
    IReadOnlyList<string> ImageUrls
);
