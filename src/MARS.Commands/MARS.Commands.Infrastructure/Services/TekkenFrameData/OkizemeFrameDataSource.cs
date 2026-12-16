using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using MARS.Commands.Application.Services.TekkenFrameData;
using Microsoft.Extensions.Options;

namespace MARS.Commands.Infrastructure.Services.TekkenFrameData;

/// <summary>
/// HTTP-клиент Okizeme: sitemap даёт список персонажей, /api/{slug} — удары.
/// </summary>
public sealed class OkizemeFrameDataSource(
    HttpClient httpClient,
    IOptions<TekkenFrameDataOptions> options
) : ITekkenFrameDataSource
{
    private static readonly Regex CharacterSlugRegex = new(
        @"<loc>[^<]*?/database/([^<\s]+)</loc>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    );

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private Uri BaseAddress =>
        httpClient.BaseAddress
        ?? new Uri(
            string.IsNullOrWhiteSpace(options.Value.BaseUrl)
                ? "https://okizeme.gg"
                : options.Value.BaseUrl
        );

    public async Task<IReadOnlyList<TekkenFrameSourceCharacter>> GetCharactersAsync(
        CancellationToken cancellationToken
    )
    {
        var baseAddress = BaseAddress;
        var sitemap = await httpClient.GetStringAsync(
            new Uri(baseAddress, "/sitemap-0.xml"),
            cancellationToken
        );
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var characters = new List<TekkenFrameSourceCharacter>();

        foreach (Match match in CharacterSlugRegex.Matches(sitemap))
        {
            var slug = match.Groups[1].Value.Trim().ToLowerInvariant();

            if (slug.Length == 0 || !seen.Add(slug))
            {
                continue;
            }

            characters.Add(
                new TekkenFrameSourceCharacter
                {
                    Slug = slug,
                    Name = NormalizeCharacterName(slug),
                    PageUrl = new Uri(baseAddress, $"/database/{slug}").AbsoluteUri,
                    ImageUrl = new Uri(
                        baseAddress,
                        $"/assets/images/{slug}-portrait.png"
                    ).AbsoluteUri,
                }
            );
        }

        return characters;
    }

    public async Task<IReadOnlyList<TekkenFrameSourceMove>> GetMovesAsync(
        string slug,
        CancellationToken cancellationToken
    )
    {
        var json = await httpClient.GetStringAsync(
            new Uri(BaseAddress, $"/api/{Uri.EscapeDataString(slug)}"),
            cancellationToken
        );
        var items = JsonSerializer.Deserialize<List<OkizemeMoveDto?>>(json, JsonOptions) ?? [];

        return
        [
            .. items
                .Where(item => item is not null)
                .Select(item => new TekkenFrameSourceMove
                {
                    Name = item!.Name,
                    Command = item.Command,
                    HitLevel = item.HitLevel,
                    Damage = item.Damage,
                    Startup = item.Startup,
                    Block = item.Block,
                    Hit = item.Hit,
                    Counter = item.Counter,
                    Recovery = item.Recovery,
                    Notes = item.Notes,
                    Tags = item.Tags,
                    Transitions = item.Transitions,
                }),
        ];
    }

    private static string NormalizeCharacterName(string slug) =>
        slug.Equals("jack-8", StringComparison.OrdinalIgnoreCase)
            ? "jack 8"
            : slug.Replace('-', ' ').Trim().ToLowerInvariant();

    private sealed class OkizemeMoveDto
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("command")]
        public string? Command { get; set; }

        [JsonPropertyName("hitLevel")]
        public string? HitLevel { get; set; }

        [JsonPropertyName("damage")]
        public string? Damage { get; set; }

        [JsonPropertyName("startup")]
        public string? Startup { get; set; }

        [JsonPropertyName("block")]
        public string? Block { get; set; }

        [JsonPropertyName("hit")]
        public string? Hit { get; set; }

        [JsonPropertyName("counter")]
        public string? Counter { get; set; }

        [JsonPropertyName("recovery")]
        public string? Recovery { get; set; }

        [JsonPropertyName("notes")]
        public string? Notes { get; set; }

        [JsonPropertyName("tags")]
        public string? Tags { get; set; }

        [JsonPropertyName("transitions")]
        public string? Transitions { get; set; }
    }
}
