using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Abstractions;

public interface IClaimCreationStore
{
    Task CreateAsync(Claim claim, int claimYear, IReadOnlyList<ClaimAuditEvent> auditEvents, CancellationToken cancellationToken);
}
