using System.Net;
using System.Text;
using MARS.Steam.Domain.Entities;
using MARS.Steam.Infrastructure.External;
using MARS.Steam.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace MARS.Steam.Tests;

/// <summary>
/// Справочник имён игр: кэш в памяти и в базе, запрос к каталогу Steam только
/// при промахе и только без ключа.
/// </summary>
public sealed class SteamStoreAppNamesTests
{
    [Fact]
    public async Task SuccessIsCachedInMemoryAndInRepository()
    {
        var handler = Respond(
            HttpStatusCode.OK,
            """{"730":{"success":true,"data":{"name":"Counter-Strike 2"}}}"""
        );
        var repository = new InMemoryAppNameRepository();
        var resolver = Create(handler, repository);

        var first = await resolver.ResolveAsync(730, TestContext.Current.CancellationToken);
        var second = await resolver.ResolveAsync(730, TestContext.Current.CancellationToken);

        Assert.Equal("Counter-Strike 2", first);
        Assert.Equal("Counter-Strike 2", second);
        Assert.Single(handler.Requests);
        Assert.Equal(1, repository.SaveCalls);
        Assert.Equal("Counter-Strike 2", repository.Items[730].Name);
    }

    [Fact]
    public async Task StoredNameSkipsCatalog()
    {
        var handler = Respond(HttpStatusCode.OK, "{}");
        var repository = new InMemoryAppNameRepository();
        repository.Items[570] = new SteamAppName { AppId = 570, Name = "Dota 2" };
        var resolver = Create(handler, repository);

        var name = await resolver.ResolveAsync(570, TestContext.Current.CancellationToken);

        Assert.Equal("Dota 2", name);
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData("""{"730":{"success":false}}""")]
    [InlineData("""{"730":{"success":true}}""")]
    [InlineData("""{"730":{"success":true,"data":{"name":"  "}}}""")]
    [InlineData("""{"other":{}}""")]
    public async Task IncompleteAnswerIsNotCached(string json)
    {
        var handler = Respond(HttpStatusCode.OK, json);
        var repository = new InMemoryAppNameRepository();
        var resolver = Create(handler, repository);

        Assert.Null(await resolver.ResolveAsync(730, TestContext.Current.CancellationToken));
        Assert.Equal(0, repository.SaveCalls);
    }

    [Fact]
    public async Task ErrorStatusAndBrokenJsonReturnNull()
    {
        var repository = new InMemoryAppNameRepository();

        Assert.Null(
            await Create(Respond(HttpStatusCode.InternalServerError, "err"), repository)
                .ResolveAsync(730, TestContext.Current.CancellationToken)
        );
        Assert.Null(
            await Create(Respond(HttpStatusCode.OK, "not json"), repository)
                .ResolveAsync(731, TestContext.Current.CancellationToken)
        );
        Assert.Null(
            await Create(
                    new StubHttpMessageHandler(
                        (_, _) => throw new HttpRequestException("нет сети")
                    ),
                    repository
                )
                .ResolveAsync(732, TestContext.Current.CancellationToken)
        );
    }

    private static StubHttpMessageHandler Respond(HttpStatusCode status, string body) =>
        new(
            (_, _) =>
                Task.FromResult(
                    new HttpResponseMessage(status)
                    {
                        Content = new StringContent(body, Encoding.UTF8, "application/json"),
                    }
                )
        );

    private static SteamStoreAppNames Create(
        StubHttpMessageHandler handler,
        InMemoryAppNameRepository repository
    ) =>
        new(
            new StubHttpClientFactory(handler),
            repository,
            new FixedTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)),
            NullLogger<SteamStoreAppNames>.Instance
        );
}
