using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed class CauseOfLossCode : SoftDeletableEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string PerilCategory { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}
