using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Policy;

namespace ClaimsModule.Domain.Claims;

public sealed class Claim : SoftDeletableEntity
{
    public string ClaimNumber { get; set; } = string.Empty;
    public Guid? PolicyId { get; set; }
    public string Status { get; set; } = "Draft";
    public Guid? AssignedHandlerId { get; set; }
    public bool ReserveOverrideEnabled { get; set; }
    public string? ReserveOverrideReason { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public ClaimsModule.Domain.Policy.Policy? Policy { get; set; }
    public LossEvent? LossEvent { get; set; }
    public ICollection<ClaimParty> Parties { get; private set; } = new List<ClaimParty>();
    public ICollection<ClaimRiskObject> RiskObjects { get; private set; } = new List<ClaimRiskObject>();
    public ICollection<ClaimValidationIssue> ValidationIssues { get; private set; } = new List<ClaimValidationIssue>();
    public ICollection<ClaimReserveComponent> ReserveComponents { get; private set; } = new List<ClaimReserveComponent>();
    public ICollection<ClaimDocument> Documents { get; private set; } = new List<ClaimDocument>();
}
