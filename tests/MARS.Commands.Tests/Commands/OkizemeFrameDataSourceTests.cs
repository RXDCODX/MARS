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

    [Fact]
    public async Task MetadataStancesAndDisplayNamesAreExtractedFromAnyChunkByAst()
    {
        var ct = TestContext.Current.CancellationToken;
        var chunk = """
            (self.webpackChunk_N_E=self.webpackChunk_N_E||[]).push([[999],{
              777: function(a, b) {
                b.Z = {
                  lili: [
                    {abbr:"MCR", desc:"Mourning Crow", input:"f+3"},
                    {abbr:"BT", desc:"Back Turn", input:null}
                  ],
                  "devil-jin": [{abbr:"MCR", desc:"Mourning Crow", input:"f+3"}]
                };
              },
              555: function(a, b) {
                b.Z = {"lili":"Lili", "devil-jin":"Devil Jin"};
              }
            }]);
            """;
        var handler = new StubHttpMessageHandler(
            new Dictionary<string, string>
            {
                ["/database/lili"] =
                    "<html><body><script src=\"/chunks/random-name.js\"></script></body></html>",
                ["/chunks/random-name.js"] = chunk,
            }
        );
        var logger = new CapturingLogger();
        var client = new OkizemeFrameDataSource(
            new HttpClient(handler) { BaseAddress = new Uri("https://okizeme.gg") },
            Options.Create(new TekkenFrameDataOptions()),
            logger: logger
        );

        var metadata = await client.GetMetadataAsync(["lili", "devil-jin"], ct);

        Assert.True(metadata.DisplayNames.ContainsKey("lili"), string.Join(" | ", logger.Messages));

        Assert.Equal("Lili", metadata.DisplayNames["lili"]);
        Assert.Equal("Devil Jin", metadata.DisplayNames["devil-jin"]);
        var liliStances = metadata.Stances["lili"];
        Assert.Contains(
            liliStances,
            stance => stance.Abbr == "MCR" && stance.Name == "Mourning Crow"
        );
        Assert.Contains(liliStances, stance => stance.Abbr == "FC" && stance.Name == "Full Crouch");
        Assert.Contains(liliStances, stance => stance.Abbr == "SS" && stance.Name == "Sidestep");
    }

    private sealed class CapturingLogger
        : Microsoft.Extensions.Logging.ILogger<OkizemeFrameDataSource>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

        public void Log<TState>(
            Microsoft.Extensions.Logging.LogLevel logLevel,
            Microsoft.Extensions.Logging.EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Messages.Add($"{logLevel}: {formatter(state, exception)} {exception}");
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
