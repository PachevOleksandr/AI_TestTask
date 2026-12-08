using ClaimsModule.Application.Abstractions;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace ClaimsModule.Application.Claims;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record ListClaimsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Status = null,
    DateOnly? DateFrom = null,
    DateOnly? DateTo = null,
    Guid? AssignedHandlerId = null,
    string? CauseOfLossCode = null,
    Guid? PolicyId = null,
    string? Search = null) : IRequest<PagedResult<ClaimListItem>>;

public sealed record ClaimListItem(
    Guid Id,
    string ClaimNumber,
    string? ClientName,
    string? PolicyNumber,
    DateOnly LossDate,
    string Status,
    decimal TotalReserves);

public sealed record ClaimPolicyDto(Guid Id, string PolicyNumber, string ClientName, string Status);
public sealed record ClaimLossEventDto(
    DateOnly LossDate, string CauseOfLossCode, string Description, string LossLocation, decimal? EstimatedLossAmount);
public sealed record ClaimPartyDto(
    Guid Id, string Role, string PartyType, string FirstName, string LastName,
    string? CompanyName, string? Email, string? Phone);
public sealed record ClaimRiskObjectDto(Guid Id, string AssetType, string Description, string? AssetReference);
public sealed record ClaimReserveSummaryDto(string ComponentType, decimal CurrentBalance, decimal PendingAmount);
public sealed record ClaimDocumentDto(Guid Id, string FileName, string ContentType, long FileSizeBytes, string? DocumentType);
public sealed record ClaimValidationIssueDto(
    Guid Id, string Code, string Severity, string Message, Guid? AcknowledgedBy, DateTimeOffset? AcknowledgedAt);
public sealed record RecheckValidationIssueResult(Guid IssueId, bool Deleted);
public sealed record ClaimAuditEventDto(
    Guid Id, string EventType, string Description, DateTimeOffset CreatedAt,
    Guid? TriggeredBy, Guid? RelatedEntityId, string? OldValues, string? NewValues, Guid? CorrelationId);
public sealed record ClaimDetailDto(
    Guid Id,
    string ClaimNumber,
    string Status,
    Guid? AssignedHandlerId,
    ClaimPolicyDto? Policy,
    ClaimLossEventDto LossEvent,
    IReadOnlyList<ClaimPartyDto> Parties,
    IReadOnlyList<ClaimRiskObjectDto> RiskObjects,
    IReadOnlyList<ClaimReserveSummaryDto> ReserveSummary,
    decimal TotalReserves,
    IReadOnlyList<ClaimDocumentDto> Documents,
    IReadOnlyList<ClaimValidationIssueDto> ValidationIssues,
    IReadOnlyList<ClaimAuditEventDto> RecentAudit);

public sealed class ListClaimsQueryValidator : AbstractValidator<ListClaimsQuery>
{
    public ListClaimsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.DateTo)
            .Must((query, dateTo) => !dateTo.HasValue || !query.DateFrom.HasValue || dateTo >= query.DateFrom)
            .WithMessage("DateTo must be on or after DateFrom.");
    }
}

public sealed record GetClaimDetailQuery(Guid ClaimId) : IRequest<ClaimDetailDto?>;
public sealed record GetClaimAuditQuery(Guid ClaimId, int Page = 1, int PageSize = 20)
    : IRequest<PagedResult<ClaimAuditEventDto>>;
public sealed record AcknowledgeValidationWarningCommand(Guid ClaimId, Guid IssueId)
    : IRequest<ClaimValidationIssueDto>;
public sealed record RecheckValidationIssueCommand(Guid ClaimId, Guid IssueId)
    : IRequest<RecheckValidationIssueResult>;

public sealed class GetClaimDetailHandler(IClaimReadStore store)
    : IRequestHandler<GetClaimDetailQuery, ClaimDetailDto?>
{
    public Task<ClaimDetailDto?> Handle(GetClaimDetailQuery request, CancellationToken cancellationToken) =>
        store.GetClaimDetailAsync(request.ClaimId, cancellationToken);
}

public sealed class GetClaimAuditQueryValidator : AbstractValidator<GetClaimAuditQuery>
{
    public GetClaimAuditQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetClaimAuditHandler(IClaimReadStore store)
    : IRequestHandler<GetClaimAuditQuery, PagedResult<ClaimAuditEventDto>>
{
    public async Task<PagedResult<ClaimAuditEventDto>> Handle(
        GetClaimAuditQuery request, CancellationToken cancellationToken) =>
        await store.GetClaimAuditAsync(request.ClaimId, request.Page, request.PageSize, cancellationToken)
        ?? throw new KeyNotFoundException();
}

public sealed class ListClaimsHandler(IClaimReadStore store)
    : IRequestHandler<ListClaimsQuery, PagedResult<ClaimListItem>>
{
    public Task<PagedResult<ClaimListItem>> Handle(ListClaimsQuery request, CancellationToken cancellationToken) =>
        store.ListClaimsAsync(request, cancellationToken);
}

public sealed class AcknowledgeValidationWarningHandler(
    IValidationAcknowledgementStore store,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<AcknowledgeValidationWarningCommand, ClaimValidationIssueDto>
{
    public async Task<ClaimValidationIssueDto> Handle(
        AcknowledgeValidationWarningCommand request, CancellationToken cancellationToken)
    {
        var issue = await store.GetValidationIssueAsync(request.ClaimId, request.IssueId, cancellationToken)
            ?? throw new KeyNotFoundException();
        if (!string.Equals(issue.Severity, "Warning", StringComparison.Ordinal))
        {
            throw new ValidationException([new ValidationFailure("issueId", "Only Warning issues can be acknowledged.")]);
        }

        if (issue.AcknowledgedAt.HasValue)
        {
            return issue;
        }

        return await store.AcknowledgeWarningAsync(
            request.ClaimId,
            request.IssueId,
            currentUser.UserId,
            timeProvider.GetUtcNow(),
            cancellationToken);
    }
}

public sealed class RecheckValidationIssueHandler(
    IValidationAcknowledgementStore store,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RecheckValidationIssueCommand, RecheckValidationIssueResult>
{
    public Task<RecheckValidationIssueResult> Handle(
        RecheckValidationIssueCommand request, CancellationToken cancellationToken) =>
        store.RecheckIssueAsync(
            request.ClaimId,
            request.IssueId,
            currentUser.UserId,
            timeProvider.GetUtcNow(),
            cancellationToken);
}
