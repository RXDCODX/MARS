using System.Net;
using System.Text;

namespace MARS.SoundRequest.Tests.Services;

/// <summary>
/// HTTP-заглушка: запоминает запросы и отдаёт заранее заданный ответ. Сети нет.
/// </summary>
internal sealed class RecordingHttpMessageHandler(
    Func<HttpRequestMessage, HttpResponseMessage> responder
) : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        Requests.Add(request);

        return Task.FromResult(responder(request));
    }

    public static HttpResponseMessage Json(
        string json,
        HttpStatusCode statusCode = HttpStatusCode.OK
    ) => new(statusCode) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}
