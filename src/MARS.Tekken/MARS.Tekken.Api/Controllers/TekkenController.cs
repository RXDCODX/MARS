using MARS.Shared.Constants.Tekken;
using MARS.Shared.Kernel;
using MARS.Tekken.Application.Models;
using MARS.Tekken.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MARS.Tekken.Api.Controllers;

[ApiController]
[Authorize(Policy = TekkenApiPolicies.ServiceApiKey)]
[Route("api/[controller]")]
public sealed class TekkenController(TekkenService service) : ControllerBase
{
    [HttpGet("status")]
    public async Task<ActionResult<OperationResult<TekkenStatusDto>>> GetStatus(
        CancellationToken cancellationToken = default
    ) => Ok(OperationResult<TekkenStatusDto>.Ok(await service.GetStatusAsync(cancellationToken)));

    [HttpGet("overlay")]
    public async Task<ActionResult<OperationResult<TekkenOverlayDto>>> GetOverlay(
        CancellationToken cancellationToken = default
    ) => Ok(OperationResult<TekkenOverlayDto>.Ok(await service.GetOverlayAsync(cancellationToken)));

    [HttpPost("target/preview")]
    public async Task<ActionResult<OperationResult<TekkenTargetPreviewDto>>> Preview(
        [FromBody] TekkenTargetRequest request,
        CancellationToken cancellationToken = default
    ) => Ok(await service.PreviewAsync(request.TekkenId, cancellationToken));

    [HttpPost("target/confirm")]
    public async Task<ActionResult<OperationResult<TekkenStatusDto>>> Confirm(
        [FromBody] TekkenTargetRequest request,
        CancellationToken cancellationToken = default
    ) => Ok(await service.ConfirmAsync(request.TekkenId, cancellationToken));

    [HttpDelete("target")]
    public async Task<ActionResult<OperationResult<TekkenStatusDto>>> DeleteTarget(
        CancellationToken cancellationToken = default
    ) => Ok(await service.DeleteTargetAsync(cancellationToken));

    [HttpPut("settings")]
    public async Task<ActionResult<OperationResult<TekkenStatusDto>>> SetSettings(
        [FromBody] TekkenPollIntervalRequest request,
        CancellationToken cancellationToken = default
    ) => Ok(await service.SetPollIntervalAsync(request.PollIntervalSeconds, cancellationToken));

    [HttpPost("refresh")]
    public async Task<ActionResult<OperationResult<TekkenStatusDto>>> Refresh(
        CancellationToken cancellationToken = default
    ) => Ok(await service.RefreshAsync(cancellationToken));
}
