using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policy;

namespace ClaimsModule.Application.Abstractions;

public interface IReferenceDataReader
{
    Task<IReadOnlyList<CauseOfLossCode>> ListActiveCausesAsync(CancellationToken cancellationToken);
    Task<CauseOfLossCode?> FindCauseAsync(string code, CancellationToken cancellationToken);
    Task<Policy?> FindPolicyAsync(Guid policyId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Policy>> SearchPoliciesAsync(string? search, CancellationToken cancellationToken);
    Task<Policy?> GetPolicyWithCoveragesAsync(Guid policyId, CancellationToken cancellationToken);
}
