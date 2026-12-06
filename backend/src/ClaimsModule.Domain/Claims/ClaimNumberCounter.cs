using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed class ClaimNumberCounter : AuditableEntity
{
    public int ClaimYear { get; set; }
    public long LastSequence { get; set; }
}
