namespace MARS.Steam.Tests.Fakes;

/// <summary>Обработчик HTTP, отвечающий заранее заданной функцией: без сети.</summary>
internal sealed class StubHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond
) : HttpMessageHandler
{
    public List<string> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        Requests.Add(request.RequestUri?.ToString() ?? string.Empty);

        return respond(request, cancellationToken);
    }
}
