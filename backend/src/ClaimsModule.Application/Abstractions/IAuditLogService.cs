namespace ClaimsModule.Application.Abstractions;

public sealed record ClaimAuditEvent(
    Guid ClaimId,
    string EventType,
    string Description,
    Guid? TriggeredBy = null,
    Guid? RelatedEntityId = null,
    string? OldValues = null,
    string? NewValues = null);

public interface IAuditLogService
{
    Task AddAsync(ClaimAuditEvent auditEvent, CancellationToken cancellationToken);
}
