using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Persistence;

public sealed class EfAuditLogService(ClaimsDbContext dbContext) : IAuditLogService
{
    public Task AddAsync(ClaimAuditEvent auditEvent, CancellationToken cancellationToken)
    {
        dbContext.ClaimAuditLogs.Add(new ClaimAuditLog
        {
            Id = Guid.NewGuid(),
            ClaimId = auditEvent.ClaimId,
            EventType = auditEvent.EventType,
            Description = auditEvent.Description,
            TriggeredBy = auditEvent.TriggeredBy,
            RelatedEntityId = auditEvent.RelatedEntityId,
            OldValues = auditEvent.OldValues,
            NewValues = auditEvent.NewValues
        });
        return Task.CompletedTask;
    }
}
