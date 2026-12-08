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
    [HttpPost("{id:guid}/documents")]
    [RequestSizeLimit(52 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 52 * 1024 * 1024)]
    public async Task<IActionResult> UploadDocument(Guid id, IFormFile file, [FromForm] string? documentType,
        CancellationToken cancellationToken)
    {
        if (file is null) return BadRequest();
        await using var stream = file.OpenReadStream();
        var result = await sender.Send(new UploadClaimDocumentCommand(
            id, stream, file.FileName, file.ContentType, file.Length, documentType), cancellationToken);
        return Created($"/api/claims/{id}/documents/{result.Id}", result);
    }

    [HttpGet("{id:guid}/documents")]
    public async Task<IActionResult> ListDocuments(Guid id, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ListClaimDocumentsQuery(id), cancellationToken));

    [HttpGet("{id:guid}/documents/{documentId:guid}")]
    public async Task<IActionResult> DownloadDocument(Guid id, Guid documentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetClaimDocumentQuery(id, documentId), cancellationToken);
        if (result.DownloadUrl is not null) return Redirect(result.DownloadUrl);
        return File(result.Content!, result.Metadata.ContentType, result.Metadata.FileName, enableRangeProcessing: true);
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        [FromQuery] DateOnly? dateFrom = null,
        [FromQuery] DateOnly? dateTo = null,
        [FromQuery] Guid? assignedHandlerId = null,
        [FromQuery] string? causeOfLossCode = null,
        [FromQuery] Guid? policyId = null,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListClaimsQuery(
            page, pageSize, status, dateFrom, dateTo, assignedHandlerId, causeOfLossCode, policyId, search), cancellationToken);
        return Ok(result);
    }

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

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetClaimDetailQuery(id), cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("{id:guid}/audit")]
    public async Task<IActionResult> GetAudit(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetClaimAuditQuery(id, page, pageSize), cancellationToken);
        return Ok(result);
    }

    [HttpPut("{id:guid}/validation-issues/{issueId:guid}/acknowledgement")]
    public async Task<IActionResult> AcknowledgeWarning(Guid id, Guid issueId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AcknowledgeValidationWarningCommand(id, issueId), cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/validation-issues/{issueId:guid}/recheck")]
    public async Task<IActionResult> RecheckValidationIssue(Guid id, Guid issueId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecheckValidationIssueCommand(id, issueId), cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/parties")]
    [ProducesResponseType<ClaimPartyDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AddParty(
        Guid id, [FromBody] CreateClaimPartyRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AddClaimPartyCommand(id, new CreateClaimParty(
            request.Role, request.PartyType, request.FirstName, request.LastName,
            request.CompanyName, request.Email, request.Phone)), cancellationToken);
        return Created($"/api/claims/{id}/parties/{result.Id}", result);
    }

    [HttpDelete("{id:guid}/parties/{partyId:guid}")]
    public async Task<IActionResult> RemoveParty(Guid id, Guid partyId, CancellationToken cancellationToken)
    {
        await sender.Send(new RemoveClaimPartyCommand(id, partyId), cancellationToken);
        return NoContent();
    }

    [HttpPut("{id:guid}/status")]
    [ProducesResponseType<TransitionClaimStatusResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> TransitionStatus(
        Guid id, [FromBody] TransitionClaimStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new TransitionClaimStatusCommand(
            id, request.ToStatus, request.ReasonCode, request.LiabilityDetermined,
            request.ConfirmOpenReserves, request.JustificationNote), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}/status-transitions")]
    public async Task<IActionResult> GetValidStatusTransitions(Guid id, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetValidClaimStatusTransitionsQuery(id), cancellationToken));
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

public sealed class TransitionClaimStatusRequest
{
    public string ToStatus { get; init; } = string.Empty;
    public string? ReasonCode { get; init; }
    public bool LiabilityDetermined { get; init; }
    public bool ConfirmOpenReserves { get; init; }
    public string? JustificationNote { get; init; }
}
