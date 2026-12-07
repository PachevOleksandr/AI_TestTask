using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence;

public sealed class EfClaimDocumentStore(ClaimsDbContext dbContext, IAuditLogService auditLogService) : IClaimDocumentStore
{
    public Task<bool> ClaimExistsAsync(Guid claimId, CancellationToken cancellationToken) =>
        dbContext.Claims.AnyAsync(claim => claim.Id == claimId, cancellationToken);

    public async Task AddAsync(ClaimDocument document, ClaimAuditEvent auditEvent, CancellationToken cancellationToken)
    {
        dbContext.ClaimDocuments.Add(document);
        await auditLogService.AddAsync(auditEvent, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ClaimDocument>> ListAsync(Guid claimId, CancellationToken cancellationToken)
    {
        if (!await ClaimExistsAsync(claimId, cancellationToken)) throw new KeyNotFoundException();
        return await dbContext.ClaimDocuments.AsNoTracking().Where(document => document.ClaimId == claimId)
            .OrderByDescending(document => document.CreatedAt).ToListAsync(cancellationToken);
    }

    public Task<ClaimDocument?> GetAsync(Guid claimId, Guid documentId, CancellationToken cancellationToken) =>
        dbContext.ClaimDocuments.AsNoTracking().SingleOrDefaultAsync(
            document => document.ClaimId == claimId && document.Id == documentId, cancellationToken);
}
