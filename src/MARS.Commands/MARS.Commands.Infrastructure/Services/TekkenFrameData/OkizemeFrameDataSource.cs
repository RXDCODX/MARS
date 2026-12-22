using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using MARS.Commands.Application.Services.TekkenFrameData;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MARS.Commands.Infrastructure.Services.TekkenFrameData;

/// <summary>
/// HTTP-клиент Okizeme: sitemap даёт список персонажей, /api/{slug} — удары,
/// а HTML-страница и её JS-чанки — display-имена и справочник стоек.
/// </summary>
public sealed class OkizemeFrameDataSource(
    HttpClient httpClient,
    IOptions<TekkenFrameDataOptions> options,
    ITekkenRedisCache? redisCache = null,
    IOptions<TekkenRedisOptions>? redisOptions = null,
    ILogger<OkizemeFrameDataSource>? logger = null
) : ITekkenFrameDataSource
{
    private const string MetadataCacheKey = "tekken:metadata:v1";

    private static readonly Regex CharacterSlugRegex = new(
        @"<loc>[^<]*?/database/([^<\s]+)</loc>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled
    );

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly JsonSerializerOptions MetadataJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly object _metadataGate = new();
    private TekkenFrameMetadata? _metadataCache;
    private DateTimeOffset _metadataLoadedAtUtc;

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

    public async Task<TekkenFrameMetadata> GetMetadataAsync(
        IReadOnlyCollection<string> rosterSlugs,
        CancellationToken cancellationToken
    )
    {
        var ttl = redisOptions?.Value.MetadataTtl ?? TimeSpan.FromHours(24);
        var now = DateTimeOffset.UtcNow;

        lock (_metadataGate)
        {
            if (_metadataCache is not null && now - _metadataLoadedAtUtc < ttl)
            {
                return _metadataCache;
            }
        }

        if (redisCache is not null)
        {
            try
            {
                var cached = await redisCache.GetStringAsync(MetadataCacheKey, cancellationToken);

                if (!string.IsNullOrWhiteSpace(cached))
                {
                    var deserialized = JsonSerializer.Deserialize<TekkenFrameMetadata>(
                        cached,
                        MetadataJsonOptions
                    );

                    if (deserialized is not null)
                    {
                        var normalized = NormalizeMetadata(deserialized);
                        SetMemoryMetadata(normalized);
                        return normalized;
                    }
                }
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger?.LogDebug(ex, "Не удалось прочитать метаданные Okizeme из Redis");
            }
        }

        try
        {
            var metadata = await FetchMetadataAsync(rosterSlugs, cancellationToken);

            if (redisCache is not null)
            {
                try
                {
                    await redisCache.SetStringAsync(
                        MetadataCacheKey,
                        JsonSerializer.Serialize(metadata, MetadataJsonOptions),
                        ttl,
                        cancellationToken
                    );
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    logger?.LogDebug(ex, "Не удалось сохранить метаданные Okizeme в Redis");
                }
            }

            SetMemoryMetadata(metadata);
            return metadata;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger?.LogWarning(
                ex,
                "Не удалось получить метаданные Okizeme из JS-чанков; используются fallback-значения"
            );
            return new TekkenFrameMetadata();
        }
    }

    public async Task<TekkenFrameSourceImage?> GetImageAsync(
        string imageUrl,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            return null;
        }

        using var response = await httpClient.GetAsync(
            new Uri(BaseAddress, imageUrl),
            cancellationToken
        );
        response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);

        return new TekkenFrameSourceImage
        {
            Bytes = bytes,
            ContentType = response.Content.Headers.ContentType?.MediaType ?? "image/png",
        };
    }

    private async Task<TekkenFrameMetadata> FetchMetadataAsync(
        IReadOnlyCollection<string> rosterSlugs,
        CancellationToken cancellationToken
    )
    {
        var baseAddress = BaseAddress;
        var pageSlug = rosterSlugs.FirstOrDefault() ?? "lili";
        var html = await httpClient.GetStringAsync(
            new Uri(baseAddress, $"/database/{Uri.EscapeDataString(pageSlug)}"),
            cancellationToken
        );
        var document = await new HtmlParser().ParseDocumentAsync(html, cancellationToken);
        var scriptUrls = document
            .QuerySelectorAll("script[src]")
            .Select(element => element.GetAttribute("src"))
            .Where(src => !string.IsNullOrWhiteSpace(src))
            .Select(src => new Uri(baseAddress, src!).AbsoluteUri)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var scripts = new List<string>();

        foreach (var scriptUrl in scriptUrls)
        {
            try
            {
                scripts.Add(await httpClient.GetStringAsync(scriptUrl, cancellationToken));
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger?.LogDebug(ex, "Не удалось скачать JS-чанк {ChunkUrl}", scriptUrl);
            }
        }

        var parsed = new OkizemeMetadataParser(logger).Parse(scripts, rosterSlugs);
        var metadata = new TekkenFrameMetadata
        {
            DisplayNames = parsed.DisplayNames,
            Stances = parsed.Stances,
        };

        foreach (
            var slug in rosterSlugs
                .Concat(metadata.Stances.Keys)
                .Concat(metadata.DisplayNames.Keys)
                .Distinct(StringComparer.OrdinalIgnoreCase)
        )
        {
            var stances = metadata.Stances.TryGetValue(slug, out var existing) ? existing : [];

            AddCommonStance(stances, "FC", "Full Crouch");
            AddCommonStance(stances, "SS", "Sidestep");
            metadata.Stances[slug] = stances;
        }

        return metadata;
    }

    private static void AddCommonStance(
        List<TekkenStanceDefinition> stances,
        string abbr,
        string name
    )
    {
        if (
            !stances.Any(stance =>
                stance
                    .Abbr.Split('/', StringSplitOptions.RemoveEmptyEntries)
                    .Any(part => part.Equals(abbr, StringComparison.OrdinalIgnoreCase))
            )
        )
        {
            stances.Add(new TekkenStanceDefinition { Abbr = abbr, Name = name });
        }
    }

    private void SetMemoryMetadata(TekkenFrameMetadata metadata)
    {
        lock (_metadataGate)
        {
            _metadataCache = metadata;
            _metadataLoadedAtUtc = DateTimeOffset.UtcNow;
        }
    }

    private static TekkenFrameMetadata NormalizeMetadata(TekkenFrameMetadata metadata) =>
        new()
        {
            DisplayNames = new Dictionary<string, string>(
                metadata.DisplayNames ?? [],
                StringComparer.OrdinalIgnoreCase
            ),
            Stances = (metadata.Stances ?? []).ToDictionary(
                pair => pair.Key,
                pair => pair.Value.ToList(),
                StringComparer.OrdinalIgnoreCase
            ),
        };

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
