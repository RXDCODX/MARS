using System.Net;
using System.Net.Http;

namespace MARS.YouTube.Tests.Fakes;

internal sealed class FakeHttpClientFactory : IHttpClientFactory, IDisposable
{
    private readonly HttpClient _client;

    public FakeHttpClientFactory(HttpStatusCode statusCode, string body)
    {
        _client = new HttpClient(new StubHttpMessageHandler(statusCode, body));
    }

    public HttpClient CreateClient(string name) => _client;

    public void Dispose() => _client.Dispose();

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _statusCode;
        private readonly string _body;

        public StubHttpMessageHandler(HttpStatusCode statusCode, string body)
        {
            _statusCode = statusCode;
            _body = body;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                new HttpResponseMessage(_statusCode)
                {
                    Content = new StringContent(_body, System.Text.Encoding.UTF8),
                }
            );
    }
}
