using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Policy;

public sealed class PolicyCoverage : SoftDeletableEntity
{
    public Guid PolicyId { get; set; }
    public string CoverageType { get; set; } = string.Empty;

    public Policy Policy { get; set; } = null!;
}
