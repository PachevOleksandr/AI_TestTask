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
    Task<RecheckValidationIssueResult> RecheckIssueAsync(
        Guid claimId, Guid issueId, Guid userId, DateTimeOffset checkedAt, CancellationToken cancellationToken);
}

public interface IClaimPartyStore
{
    Task<ClaimPartyDto> AddAsync(
        Guid claimId, CreateClaimParty party, Guid actorId, CancellationToken cancellationToken);
    Task RemoveAsync(Guid claimId, Guid partyId, Guid actorId, CancellationToken cancellationToken);
}

public interface IClaimLifecycleStore
{
    Task<ValidClaimStatusTransitionsDto> GetValidNextStatusesAsync(
        Guid claimId, string actorRole, CancellationToken cancellationToken);
    Task<TransitionClaimStatusResult> TransitionAsync(
        TransitionClaimStatusCommand command, Guid actorId, string actorRole, CancellationToken cancellationToken);
}
