using MARS.Shared.Contracts.WaifuGacha.Rest;
using MARS.Shared.Kernel;
using MARS.WaifuGacha.Host.Services;
using MARS.WaifuGacha.Infrastructure.Postgres.Services;
using Microsoft.AspNetCore.Mvc;

namespace MARS.WaifuGacha.Host.Controllers;

[ApiController]
[Route("api/WaifuRoll/prizes")]
public sealed class WaifuRollCatalogController(
    WaifuPrizesService waifuPrizesService,
    MikuRollService mikuRollService,
    FumoRollService fumoRollService,
    FrogRollService frogRollService,
    RouletteImageProxyService imageProxyService,
    ILogger<WaifuRollCatalogController> logger
) : ControllerBase
{
    [HttpGet("waifus")]
    public async Task<ActionResult<OperationResult<ICollection<RoulettePrizeDto>>>> GetWaifuPrizes(
        CancellationToken cancellationToken = default
    )
    {
        var result = await waifuPrizesService.GetWaifuPrizesAsync(cancellationToken);
        return ToPrizeResult(
            result,
            static prize => new RoulettePrizeDto(prize.Id, prize.Image, prize.Text)
        );
    }

    [HttpGet("miku")]
    public async Task<ActionResult<OperationResult<ICollection<RoulettePrizeDto>>>> GetMikuPrizes(
        CancellationToken cancellationToken = default
    )
    {
        var result = await mikuRollService.GetMikuPrizesAsync(cancellationToken);
        return ToPrizeResult(
            result,
            static prize => new RoulettePrizeDto(prize.Id, prize.Image, prize.Text)
        );
    }

    [HttpGet("fumos")]
    public async Task<ActionResult<OperationResult<ICollection<RoulettePrizeDto>>>> GetFumoPrizes(
        CancellationToken cancellationToken = default
    )
    {
        var result = await fumoRollService.GetFumoPrizesAsync(cancellationToken);
        return ToPrizeResult(
            result,
            static prize => new RoulettePrizeDto(prize.Id, prize.Image, prize.Text)
        );
    }

    [HttpGet("frogs")]
    public async Task<ActionResult<OperationResult<ICollection<RoulettePrizeDto>>>> GetFrogPrizes(
        CancellationToken cancellationToken = default
    )
    {
        var result = await frogRollService.GetFrogPrizesAsync(cancellationToken);
        return ToPrizeResult(
            result,
            static prize => new RoulettePrizeDto(prize.Id, prize.Image, prize.Text)
        );
    }

    [HttpGet("images/proxy")]
    public async Task<IActionResult> ProxyImage(
        [FromQuery] string? url,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var result = await imageProxyService.ProxyAsync(url, cancellationToken);
            return File(result.Bytes, result.ContentType);
        }
        catch (ImageProxyException ex)
        {
            logger.LogWarning(ex, "Roulette image proxy rejected request");
            return StatusCode(ex.StatusCode, ex.Message);
        }
    }

    private ActionResult<OperationResult<ICollection<RoulettePrizeDto>>> ToPrizeResult<TPrize>(
        OperationResult<ICollection<TPrize>> result,
        Func<TPrize, RoulettePrizeDto> map
    )
    {
        if (!result.Success || result.Result is null)
        {
            return Ok(
                OperationResult<ICollection<RoulettePrizeDto>>.Fail(
                    result.ErrorMessage ?? "Ошибка при получении призов"
                )
            );
        }

        return Ok(
            OperationResult<ICollection<RoulettePrizeDto>>.Ok(result.Result.Select(map).ToList())
        );
    }
}
