using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Policy;

public sealed class Policy : SoftDeletableEntity
{
    public string PolicyNumber { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public DateOnly EffectiveDate { get; set; }
    public DateOnly ExpirationDate { get; set; }
    public string Status { get; set; } = string.Empty;

    public ICollection<PolicyCoverage> Coverages { get; private set; } = new List<PolicyCoverage>();
}
