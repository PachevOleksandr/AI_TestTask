using ClaimsModule.Domain.Common;

namespace ClaimsModule.Persistence;

public sealed class IdempotencyRecord : AuditableEntity
{
    public string ScopeHash { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public string ResponseType { get; set; } = string.Empty;
    public string ResponseBody { get; set; } = string.Empty;
}
