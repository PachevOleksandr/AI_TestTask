using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed class ClaimReserveComponent : SoftDeletableEntity
{
    public Guid ClaimId { get; set; }
    public string ComponentType { get; set; } = string.Empty;
    public decimal CurrentAmount { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public Claim Claim { get; set; } = null!;
    public ICollection<ReserveHistory> History { get; private set; } = new List<ReserveHistory>();
}
