using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed class LossEvent : SoftDeletableEntity
{
    public Guid ClaimId { get; set; }
    public DateOnly LossDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public string CauseOfLossCode { get; set; } = string.Empty;
    public string LossLocation { get; set; } = string.Empty;
    public decimal? EstimatedLossAmount { get; set; }

    public Claim Claim { get; set; } = null!;
}
