namespace MARS.Steam.Tests.Fakes;

/// <summary>Фабрика HttpClient поверх <see cref="StubHttpMessageHandler" />.</summary>
/// <remarks>
/// Базовый адрес задан как в <c>AddSteamIntegration</c>: клиенты сервиса
/// запрашивают относительные пути.
/// </remarks>
internal sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) =>
        new(handler, disposeHandler: false) { BaseAddress = new Uri("http://stub.local/") };
}
