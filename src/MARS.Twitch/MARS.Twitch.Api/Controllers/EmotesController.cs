using System.Security.Cryptography;
using MARS.Shared.Contracts.Models;
using MARS.Twitch.Application.Models;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Services.Emotes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MARS.Twitch.Api.Controllers;

[ApiController]
[Route("api/Twitch/emotes")]
public class EmotesController(
    IEmoteCatalogCache cache,
    IDbContextFactory<TwitchDbContext> dbContextFactory,
    ILogger<EmotesController> logger
) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<OperationResult<List<EmoteDto>>>> GetCatalog(
        CancellationToken cancellationToken = default
    )
    {
        ActionResult<OperationResult<List<EmoteDto>>> result;
        try
        {
            var entries = await cache.GetCatalogAsync(cancellationToken);
            if (entries is null || entries.Count == 0)
            {
                entries = await LoadCatalogFromDatabaseAsync(cancellationToken);
                if (entries.Count > 0)
                {
                    await cache.SetCatalogAsync(entries, cancellationToken);
                }
            }

            result = Ok(OperationResult<List<EmoteDto>>.Ok(entries.Select(ToDto).ToList()));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при получении каталога эмодзи");
            result = Ok(
                OperationResult<List<EmoteDto>>.Fail("Ошибка при получении каталога эмодзи")
            );
        }

        return result;
    }

    [HttpGet("{provider}/{scope}/{emoteId}/image")]
    public async Task<IActionResult> GetImage(
        string provider,
        string scope,
        string emoteId,
        CancellationToken cancellationToken = default
    )
    {
        var normalizedProvider = provider.ToLowerInvariant();
        var normalizedScope = scope.ToLowerInvariant();

        try
        {
            var cached = await cache.GetImageAsync(
                normalizedProvider,
                normalizedScope,
                emoteId,
                cancellationToken
            );

            byte[] bytes;
            string contentType;
            if (cached is not null)
            {
                bytes = cached.Value.Bytes;
                contentType = cached.Value.ContentType;
            }
            else
            {
                await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
                var emote = await db
                    .Emotes.AsNoTracking()
                    .FirstOrDefaultAsync(
                        e =>
                            e.Provider == normalizedProvider
                            && e.Scope == normalizedScope
                            && e.EmoteId == emoteId,
                        cancellationToken
                    );
                if (emote is null)
                {
                    return NotFound();
                }

                bytes = emote.ImageBytes;
                contentType = emote.ContentType;
                await cache.SetImageAsync(
                    normalizedProvider,
                    normalizedScope,
                    emoteId,
                    bytes,
                    contentType,
                    cancellationToken
                );
            }

            var etag = $"\"{Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()}\"";
            Response.Headers["ETag"] = etag;
            Response.Headers["Cache-Control"] = "public, max-age=604800, immutable";
            if (Request.Headers.IfNoneMatch.ToString().Contains(etag, StringComparison.Ordinal))
            {
                return StatusCode(StatusCodes.Status304NotModified);
            }

            return File(bytes, contentType);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Ошибка при получении изображения эмодзи {Provider}/{Scope}/{EmoteId}",
                normalizedProvider,
                normalizedScope,
                emoteId
            );
            return StatusCode(StatusCodes.Status500InternalServerError);
        }
    }

    private async Task<List<EmoteCatalogEntry>> LoadCatalogFromDatabaseAsync(
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Emotes.AsNoTracking()
            .Select(e => new EmoteCatalogEntry
            {
                Provider = e.Provider,
                Scope = e.Scope,
                EmoteId = e.EmoteId,
                Name = e.Name,
                Flags = e.Flags,
                Animated = e.Animated,
                ZeroWidth = e.ZeroWidth,
                Width = e.Width,
                Height = e.Height,
                ContentType = e.ContentType,
            })
            .ToListAsync(cancellationToken);
    }

    private static EmoteDto ToDto(EmoteCatalogEntry entry) =>
        new()
        {
            Provider = entry.Provider,
            Scope = entry.Scope,
            EmoteId = entry.EmoteId,
            Name = entry.Name,
            Flags = entry.Flags,
            Animated = entry.Animated,
            ZeroWidth = entry.ZeroWidth,
            Width = entry.Width,
            Height = entry.Height,
            ImageUrl =
                $"/api/Twitch/emotes/{Uri.EscapeDataString(entry.Provider)}/{Uri.EscapeDataString(entry.Scope)}/{Uri.EscapeDataString(entry.EmoteId)}/image",
        };
}
