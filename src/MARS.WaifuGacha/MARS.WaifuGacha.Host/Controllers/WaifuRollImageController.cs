using MARS.WaifuGacha.Host.Services;
using Microsoft.AspNetCore.Mvc;

namespace MARS.WaifuGacha.Host.Controllers;

[ApiController]
[Route("api/WaifuRoll")]
public sealed class WaifuRollImageController(
    RouletteImageProxyService imageProxyService,
    ILogger<WaifuRollImageController> logger
) : ControllerBase
{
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
            logger.LogWarning(ex, "Waifu roulette image proxy rejected request");
            return StatusCode(ex.StatusCode, ex.Message);
        }
    }
}
