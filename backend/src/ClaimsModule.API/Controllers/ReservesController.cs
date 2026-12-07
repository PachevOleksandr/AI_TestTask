using ClaimsModule.Application.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

[ApiController]
[Authorize(Policy = "Handler")]
[Route("api/claims/{claimId:guid}")]
public sealed class ReservesController(ISender sender) : ControllerBase
{
    [HttpPost("reserves")]
    [ProducesResponseType<ReserveCommandResult>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        Guid claimId, [FromBody] CreateReserveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateReserveCommand(
            claimId, request.ComponentType, request.Amount, request.Reason), cancellationToken);
        return Created($"/api/claims/{claimId}/reserves/{result.ReserveId}", result);
    }

    [HttpGet("reserves")]
    public async Task<IActionResult> List(Guid claimId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListReservesQuery(claimId), cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("reserves/history")]
    public async Task<IActionResult> History(
        Guid claimId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetReserveHistoryQuery(claimId, page, pageSize), cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("reserves/{reserveId:guid}/approve")]
    public async Task<IActionResult> Approve(Guid claimId, Guid reserveId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ApproveReserveCommand(claimId, reserveId), cancellationToken));

    [HttpPost("reserves/{reserveId:guid}/reject")]
    public async Task<IActionResult> Reject(
        Guid claimId,
        Guid reserveId,
        [FromBody] RejectReserveRequest request,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new RejectReserveCommand(claimId, reserveId, request.Reason), cancellationToken));

    [HttpPost("reserves/{reserveId:guid}/retract")]
    public async Task<IActionResult> Retract(Guid claimId, Guid reserveId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new RetractReserveCommand(claimId, reserveId), cancellationToken));

    [HttpPost("reserves/{reserveId:guid}/retry-posting")]
    public async Task<IActionResult> RetryPosting(Guid claimId, Guid reserveId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new RetryReservePostingCommand(claimId, reserveId), cancellationToken));

    [HttpPut("reserve-override")]
    [Authorize(Policy = "Manager")]
    public async Task<IActionResult> SetOverride(
        Guid claimId, [FromBody] SetReserveOverrideRequest request, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new SetReserveOverrideCommand(claimId, request.Reason), cancellationToken));
}

public sealed class CreateReserveRequest
{
    public string ComponentType { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string Reason { get; init; } = string.Empty;
}

public sealed class RejectReserveRequest
{
    public string Reason { get; init; } = string.Empty;
}

public sealed class SetReserveOverrideRequest
{
    public string Reason { get; init; } = string.Empty;
}
