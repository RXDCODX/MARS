using System.Net;
using System.Text;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Infrastructure.Services;
using MARS.Twitch.Infrastructure.Services.Emotes;

namespace MARS.Twitch.Tests.Services;

internal sealed class InMemoryEmoteCatalogCache : IEmoteCatalogCache
{
    public IReadOnlyList<EmoteCatalogEntry>? Catalog { get; private set; }
    public Dictionary<string, (byte[] Bytes, string ContentType)> Images { get; } =
        new(StringComparer.Ordinal);
    public IReadOnlyList<string> SevenTvNames { get; private set; } = [];

    public Task<IReadOnlyList<EmoteCatalogEntry>?> GetCatalogAsync(
        CancellationToken cancellationToken
    ) => Task.FromResult(Catalog);

    public Task SetCatalogAsync(
        IReadOnlyList<EmoteCatalogEntry> entries,
        CancellationToken cancellationToken
    )
    {
        Catalog = entries.ToList();
        return Task.CompletedTask;
    }

    public Task<(byte[] Bytes, string ContentType)?> GetImageAsync(
        string provider,
        string scope,
        string emoteId,
        CancellationToken cancellationToken
    ) =>
        Task.FromResult(
            Images.TryGetValue(Key(provider, scope, emoteId), out var image)
                ? ((byte[] Bytes, string ContentType)?)image
                : null
        );

    public Task SetImageAsync(
        string provider,
        string scope,
        string emoteId,
        byte[] bytes,
        string contentType,
        CancellationToken cancellationToken
    )
    {
        Images[Key(provider, scope, emoteId)] = (bytes, contentType);
        return Task.CompletedTask;
    }

    public Task SetSevenTvNamesAsync(
        IReadOnlyCollection<string> names,
        CancellationToken cancellationToken
    )
    {
        SevenTvNames = names.ToList();
        return Task.CompletedTask;
    }

    public static string Key(string provider, string scope, string emoteId) =>
        $"{provider}:{scope}:{emoteId}";
}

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

internal sealed class StubHttpMessageHandler(
    Func<HttpRequestMessage, HttpResponseMessage> responder
) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    ) => Task.FromResult(responder(request));

    public static HttpResponseMessage Json(
        string json,
        HttpStatusCode status = HttpStatusCode.OK
    ) => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Image(
        byte[] bytes,
        string contentType = "image/webp",
        HttpStatusCode status = HttpStatusCode.OK
    ) =>
        new(status)
        {
            Content = new ByteArrayContent(bytes)
            {
                Headers =
                {
                    ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType),
                },
            },
        };
}

internal sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
}

internal sealed class FakeTokenAvailabilityNotifier : ITokenAvailabilityNotifier
{
    public event Action? TokenAvailable;

    public int SubscriberCount => TokenAvailable?.GetInvocationList().Length ?? 0;

    public void Notify()
    {
        TokenAvailable?.Invoke();
    }
}

internal sealed class FakeEmoteImageDownloader : IEmoteImageDownloader
{
    public int Calls { get; private set; }
    public Func<IReadOnlyList<string>, DownloadedEmoteImage?> Handler { get; init; } =
        urls => new DownloadedEmoteImage([1, 2, 3], "image/webp");

    public Task<DownloadedEmoteImage?> DownloadAsync(
        IReadOnlyList<string> imageUrls,
        CancellationToken cancellationToken
    )
    {
        Calls++;
        return Task.FromResult(Handler(imageUrls));
    }
}
