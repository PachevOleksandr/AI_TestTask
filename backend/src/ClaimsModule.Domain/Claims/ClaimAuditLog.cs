using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed class ClaimAuditLog : AppendOnlyEntity
{
    public Guid ClaimId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string Description { get; set; } = string.Empty;
    public Guid? TriggeredBy { get; set; }
    public Guid? RelatedEntityId { get; set; }
    public Guid? CorrelationId { get; set; }

    public Claim Claim { get; set; } = null!;
}
