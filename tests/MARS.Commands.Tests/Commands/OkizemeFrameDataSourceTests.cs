using System.Net;
using System.Text;
using MARS.Commands.Application.Services.TekkenFrameData;
using MARS.Commands.Infrastructure.Services.TekkenFrameData;
using Microsoft.Extensions.Options;

namespace MARS.Commands.Tests.Commands;

public sealed class OkizemeFrameDataSourceTests
{
    [Fact]
    public async Task CharactersAreReadFromSitemapAndDeduplicated()
    {
        var ct = TestContext.Current.CancellationToken;
        var handler = new StubHttpMessageHandler(
            new Dictionary<string, string>
            {
                ["/sitemap-0.xml"] = """
                <urlset>
                  <url><loc>https://okizeme.gg/database/devil-jin</loc></url>
                  <url><loc>https://okizeme.gg/database/jack-8</loc></url>
                  <url><loc>https://okizeme.gg/database/devil-jin</loc></url>
                  <url><loc>https://okizeme.gg/about</loc></url>
                </urlset>
                """,
            }
        );
        var client = new OkizemeFrameDataSource(
            new HttpClient(handler) { BaseAddress = new Uri("https://okizeme.gg") },
            Options.Create(new TekkenFrameDataOptions())
        );

        var characters = await client.GetCharactersAsync(ct);

        Assert.Equal(2, characters.Count);
        Assert.Equal("devil-jin", characters[0].Slug);
        Assert.Equal("devil jin", characters[0].Name);
        Assert.Equal("https://okizeme.gg/database/devil-jin", characters[0].PageUrl);
        Assert.Equal(
            "https://okizeme.gg/assets/images/devil-jin-portrait.png",
            characters[0].ImageUrl
        );
        Assert.Equal("jack 8", characters[1].Name);
    }

    [Fact]
    public async Task MovesAreDeserializedFromApi()
    {
        var ct = TestContext.Current.CancellationToken;
        var json = """
            [
              {
                "command": "2+3",
                "name": "Heat Burst",
                "hitLevel": "m",
                "damage": "12",
                "startup": "i16",
                "block": "+1",
                "hit": "+2c",
                "counter": null,
                "recovery": "r30",
                "notes": "* Heat Burst",
                "tags": "hb pc7~16",
                "transitions": "MCR"
              },
              null
            ]
            """;
        var handler = new StubHttpMessageHandler(
            new Dictionary<string, string> { ["/api/devil-jin"] = json }
        );
        var client = new OkizemeFrameDataSource(
            new HttpClient(handler) { BaseAddress = new Uri("https://okizeme.gg") },
            Options.Create(new TekkenFrameDataOptions())
        );

        var moves = await client.GetMovesAsync("devil-jin", ct);
        var move = Assert.Single(moves);

        Assert.Equal("2+3", move.Command);
        Assert.Equal("Heat Burst", move.Name);
        Assert.Equal("i16", move.Startup);
        Assert.Equal("r30", move.Recovery);
        Assert.Equal("hb pc7~16", move.Tags);
        Assert.Equal("MCR", move.Transitions);
    }

    private sealed class StubHttpMessageHandler(Dictionary<string, string> responses)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            var found = responses.TryGetValue(path, out var body);
            return Task.FromResult(
                new HttpResponseMessage(found ? HttpStatusCode.OK : HttpStatusCode.NotFound)
                {
                    Content = new StringContent(
                        body ?? string.Empty,
                        Encoding.UTF8,
                        "application/json"
                    ),
                }
            );
        }
    }
}
