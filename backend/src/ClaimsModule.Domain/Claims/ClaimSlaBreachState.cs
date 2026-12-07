using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed class ClaimSlaBreachState : AuditableEntity
{
    public Guid ClaimId { get; set; }
    public DateTimeOffset LastBreachAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
