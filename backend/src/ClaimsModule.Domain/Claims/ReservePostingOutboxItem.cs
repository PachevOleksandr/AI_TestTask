using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed class ReservePostingOutboxItem : AuditableEntity
{
    public Guid ReserveHistoryId { get; set; }
    public Guid ReserveTransactionId { get; set; }
    public Guid ClaimId { get; set; }
    public int ChangeSequence { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public int DispatchAttempts { get; set; }
    public DateTimeOffset? LastAttemptAt { get; set; }
    public DateTimeOffset? NextAttemptAt { get; set; }
    public DateTimeOffset? DispatchedAt { get; set; }
    public string? HangfireJobId { get; set; }
    public string? LastError { get; set; }
}
