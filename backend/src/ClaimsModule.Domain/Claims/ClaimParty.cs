using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed class ClaimParty : SoftDeletableEntity
{
    public Guid ClaimId { get; set; }
    public string Role { get; set; } = string.Empty;
    public string PartyType { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? CompanyName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }

    public Claim Claim { get; set; } = null!;
}
