using ClaimsModule.Application.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

[ApiController]
[Authorize(Policy = "Handler")]
[Route("api/claims")]
public sealed class ClaimsController(ISender sender) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<CreateClaimResult>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create([FromBody] CreateClaimRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateClaimCommand(
            request.PolicyId,
            request.LossDate,
            request.CauseOfLossCode,
            request.LossDescription,
            request.LossLocation,
            request.EstimatedLossAmount,
            (request.Parties ?? []).Select(party => new CreateClaimParty(
                party.Role, party.PartyType, party.FirstName, party.LastName,
                party.CompanyName, party.Email, party.Phone)).ToArray(),
            (request.RiskObjects ?? []).Select(risk => new CreateClaimRiskObject(
                risk.AssetType, risk.Description, risk.AssetReference)).ToArray(),
            request.InitialReserve is null ? null : new CreateInitialReserve(
                request.InitialReserve.ComponentType,
                request.InitialReserve.Amount,
                request.InitialReserve.Reason)), cancellationToken);

        return Created($"/api/claims/{result.Id}", result);
    }
}

public sealed class CreateClaimRequest
{
    public Guid? PolicyId { get; init; }
    public DateOnly LossDate { get; init; }
    public string? CauseOfLossCode { get; init; }
    public string? LossDescription { get; init; }
    public string? LossLocation { get; init; }
    public decimal? EstimatedLossAmount { get; init; }
    public IReadOnlyList<CreateClaimPartyRequest> Parties { get; init; } = [];
    public IReadOnlyList<CreateClaimRiskObjectRequest> RiskObjects { get; init; } = [];
    public CreateInitialReserveRequest? InitialReserve { get; init; }
}

public sealed class CreateClaimPartyRequest
{
    public string Role { get; init; } = string.Empty;
    public string PartyType { get; init; } = string.Empty;
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public string? CompanyName { get; init; }
    public string? Email { get; init; }
    public string? Phone { get; init; }
}

public sealed class CreateClaimRiskObjectRequest
{
    public string AssetType { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string? AssetReference { get; init; }
}

public sealed class CreateInitialReserveRequest
{
    public string ComponentType { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string? Reason { get; init; }
}
