using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed class ClaimRiskObject : SoftDeletableEntity
{
    public Guid ClaimId { get; set; }
    public string AssetType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? AssetReference { get; set; }

    public Claim Claim { get; set; } = null!;
}
