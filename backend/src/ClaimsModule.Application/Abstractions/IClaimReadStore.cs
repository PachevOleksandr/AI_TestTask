using ClaimsModule.Application.Claims;

namespace ClaimsModule.Application.Abstractions;

public interface IClaimReadStore
{
    Task<PagedResult<ClaimListItem>> ListClaimsAsync(ListClaimsQuery query, CancellationToken cancellationToken);
    Task<ClaimDetailDto?> GetClaimDetailAsync(Guid claimId, CancellationToken cancellationToken);
    Task<PagedResult<ClaimAuditEventDto>?> GetClaimAuditAsync(
        Guid claimId, int page, int pageSize, CancellationToken cancellationToken);
}

public interface IValidationAcknowledgementStore
{
    Task<ClaimValidationIssueDto?> GetValidationIssueAsync(
        Guid claimId, Guid issueId, CancellationToken cancellationToken);
    Task<ClaimValidationIssueDto> AcknowledgeWarningAsync(
        Guid claimId, Guid issueId, Guid userId, DateTimeOffset acknowledgedAt, CancellationToken cancellationToken);
}
