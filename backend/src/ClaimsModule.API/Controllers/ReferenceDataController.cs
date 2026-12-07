using ClaimsModule.Application.ReferenceData;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public sealed class ReferenceDataController(ISender sender) : ControllerBase
{
    [HttpGet("causes-of-loss")]
    public async Task<IActionResult> ListCauses(CancellationToken cancellationToken) =>
        Ok((await sender.Send(new ListActiveCausesQuery(), cancellationToken))
            .Select(cause => new { cause.Id, cause.Code, cause.Name, cause.PerilCategory }));

    [HttpGet("policies/search")]
    public async Task<IActionResult> SearchPolicies([FromQuery] string? q, CancellationToken cancellationToken) =>
        Ok((await sender.Send(new SearchPoliciesQuery(q), cancellationToken))
            .Select(policy => new
            {
                policy.Id,
                policy.PolicyNumber,
                policy.ClientName,
                policy.EffectiveDate,
                policy.ExpirationDate,
                policy.Status
            }));

    [HttpGet("policies/{id:guid}/coverage")]
    public async Task<IActionResult> GetCoverage(Guid id, CancellationToken cancellationToken)
    {
        var policy = await sender.Send(new GetPolicyCoverageQuery(id), cancellationToken);
        return policy is null
            ? NotFound()
            : Ok(new
            {
                policy.Id,
                policy.PolicyNumber,
                policy.ClientName,
                policy.EffectiveDate,
                policy.ExpirationDate,
                policy.Status,
                coverages = policy.Coverages.Select(coverage => coverage.CoverageType)
            });
    }
}
