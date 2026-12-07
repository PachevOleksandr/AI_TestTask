using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Abstractions;

public interface IStorageService
{
    string Provider { get; }
    Task StoreAsync(string key, Stream content, string contentType, CancellationToken cancellationToken);
    Task DeleteAsync(string key, CancellationToken cancellationToken);
    Task<string?> GetDownloadUrlAsync(string key, CancellationToken cancellationToken);
    Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken);
}

public interface IClaimDocumentStore
{
    Task<bool> ClaimExistsAsync(Guid claimId, CancellationToken cancellationToken);
    Task AddAsync(ClaimDocument document, ClaimAuditEvent auditEvent, CancellationToken cancellationToken);
    Task<IReadOnlyList<ClaimDocument>> ListAsync(Guid claimId, CancellationToken cancellationToken);
    Task<ClaimDocument?> GetAsync(Guid claimId, Guid documentId, CancellationToken cancellationToken);
}
