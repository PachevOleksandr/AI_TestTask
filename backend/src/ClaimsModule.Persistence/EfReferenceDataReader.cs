using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policy;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence;

public sealed class EfReferenceDataReader(ClaimsDbContext dbContext) : IReferenceDataReader
{
    public async Task<IReadOnlyList<CauseOfLossCode>> ListActiveCausesAsync(CancellationToken cancellationToken) =>
        await dbContext.CauseOfLossCodes.AsNoTracking()
            .Where(cause => cause.IsActive)
            .OrderBy(cause => cause.Name)
            .ToListAsync(cancellationToken);

    public Task<CauseOfLossCode?> FindCauseAsync(string code, CancellationToken cancellationToken) =>
        dbContext.CauseOfLossCodes.AsNoTracking()
            .SingleOrDefaultAsync(cause => cause.Code == code, cancellationToken);

    public Task<Policy?> FindPolicyAsync(Guid policyId, CancellationToken cancellationToken) =>
        dbContext.Policies.AsNoTracking()
            .SingleOrDefaultAsync(policy => policy.Id == policyId, cancellationToken);

    public async Task<IReadOnlyList<Policy>> SearchPoliciesAsync(string? search, CancellationToken cancellationToken)
    {
        var query = dbContext.Policies.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(policy => policy.PolicyNumber.Contains(term) || policy.ClientName.Contains(term));
        }

        return await query.OrderBy(policy => policy.PolicyNumber)
            .Take(50)
            .ToListAsync(cancellationToken);
    }

    public Task<Policy?> GetPolicyWithCoveragesAsync(Guid policyId, CancellationToken cancellationToken) =>
        dbContext.Policies.AsNoTracking()
            .Include(policy => policy.Coverages)
            .SingleOrDefaultAsync(policy => policy.Id == policyId, cancellationToken);
}
