using System.Diagnostics.CodeAnalysis;
using MARS.Commands.Application.Services.TekkenFrameData;
using MARS.Platform.Infrastructure.Web.AspNetCore.Extensions;
using MARS.Shared.Constants.Platform;
using MARS.Shared.Kernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Commands.Api.Controllers;

[ApiController]
[Authorize(Policy = ServiceAuthExtensionsConstants.PolicyName)]
[Route("api/[controller]")]
[ExcludeFromCodeCoverage]
public sealed class FramedataController(
    ITekkenFrameDataService frameData,
    ILogger<FramedataController> logger
) : ControllerBase
{
    [HttpGet("characters")]
    public async Task<
        ActionResult<OperationResult<IReadOnlyList<TekkenCharacterSummaryDto>>>
    > GetCharacters(CancellationToken cancellationToken = default)
    {
        try
        {
            var characters = await frameData.GetCharactersAsync(cancellationToken);
            return Ok(OperationResult<IReadOnlyList<TekkenCharacterSummaryDto>>.Ok(characters));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось получить список персонажей Tekken");
            return Ok(
                OperationResult<IReadOnlyList<TekkenCharacterSummaryDto>>.Fail(
                    "Не удалось получить список персонажей.",
                    System.Net.HttpStatusCode.ServiceUnavailable
                )
            );
        }
    }

    [HttpGet("characters/{slug}")]
    public async Task<ActionResult<OperationResult<TekkenCharacterDetailDto?>>> GetCharacter(
        string slug,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var character = await frameData.GetCharacterAsync(slug, cancellationToken);
            return character is null
                ? Ok(
                    OperationResult<TekkenCharacterDetailDto?>.Fail(
                        $"Персонаж '{slug}' не найден.",
                        System.Net.HttpStatusCode.NotFound
                    )
                )
                : Ok(OperationResult<TekkenCharacterDetailDto?>.Ok(character));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось получить персонажа {Slug}", slug);
            return Ok(
                OperationResult<TekkenCharacterDetailDto?>.Fail(
                    "Не удалось получить персонажа.",
                    System.Net.HttpStatusCode.ServiceUnavailable
                )
            );
        }
    }

    [HttpGet("search")]
    public async Task<ActionResult<OperationResult<TekkenSearchResponseDto>>> Search(
        [FromQuery] string? q = null,
        [FromQuery] int limit = 100,
        [FromQuery] int offset = 0,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var result = await frameData.SearchAsync(
                q ?? string.Empty,
                limit,
                offset,
                cancellationToken
            );
            return Ok(OperationResult<TekkenSearchResponseDto>.Ok(result));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось выполнить поиск по фреймдате Tekken");
            return Ok(
                OperationResult<TekkenSearchResponseDto>.Fail(
                    "Не удалось выполнить поиск.",
                    System.Net.HttpStatusCode.ServiceUnavailable
                )
            );
        }
    }

    [HttpGet("characters/{slug}/image")]
    public async Task<IActionResult> GetImage(
        string slug,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var image = await frameData.GetCharacterImageAsync(slug, cancellationToken);

            if (image is null || image.Bytes.Length == 0)
            {
                return NotFound();
            }

            Response.Headers.CacheControl = "public,max-age=86400";
            Response.Headers.ETag = image.ETag;

            if (
                Request.Headers.IfNoneMatch.Any(value =>
                    value is not null
                    && value.Trim().Equals(image.ETag, StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                return StatusCode(StatusCodes.Status304NotModified);
            }

            return File(image.Bytes, image.ContentType, enableRangeProcessing: false);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось получить изображение персонажа {Slug}", slug);
            return NotFound();
        }
    }

    [HttpPost("characters/{slug}/aliases")]
    public async Task<ActionResult<OperationResult<IReadOnlyList<string>>>> AddAlias(
        string slug,
        [FromBody] TekkenAliasRequest request,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var aliases = await frameData.AddAliasAsync(slug, request.Alias, cancellationToken);
            return Ok(OperationResult<IReadOnlyList<string>>.Ok(aliases));
        }
        catch (ArgumentException ex)
        {
            return Ok(OperationResult<IReadOnlyList<string>>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось добавить алиас для персонажа {Slug}", slug);
            return Ok(
                OperationResult<IReadOnlyList<string>>.Fail(
                    "Не удалось сохранить алиас.",
                    System.Net.HttpStatusCode.InternalServerError
                )
            );
        }
    }

    [HttpDelete("characters/{slug}/aliases/{alias}")]
    public async Task<ActionResult<OperationResult<IReadOnlyList<string>>>> RemoveAlias(
        string slug,
        string alias,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var aliases = await frameData.RemoveAliasAsync(slug, alias, cancellationToken);
            return Ok(OperationResult<IReadOnlyList<string>>.Ok(aliases));
        }
        catch (ArgumentException ex)
        {
            return Ok(OperationResult<IReadOnlyList<string>>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось удалить алиас у персонажа {Slug}", slug);
            return Ok(
                OperationResult<IReadOnlyList<string>>.Fail(
                    "Не удалось удалить алиас.",
                    System.Net.HttpStatusCode.InternalServerError
                )
            );
        }
    }
}
