using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed class ReserveHistory : AppendOnlyEntity
{
    public Guid ReserveTransactionId { get; set; }
    public Guid ClaimId { get; set; }
    public Guid ReserveComponentId { get; set; }
    public int ChangeSequence { get; set; }
    public decimal Amount { get; set; }
    public decimal PreviousAmount { get; set; }
    public decimal NewAmount { get; set; }
    public string ChangeReason { get; set; } = string.Empty;
    public Guid ChangedBy { get; set; }
    public string Status { get; set; } = string.Empty;
    // Immutable ledger constraint: posting outcomes must be recorded append-only or
    // projected separately; a Hangfire job must never update this history row.
    public Guid? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public string? RejectionReason { get; set; }
    public string PostingStatus { get; set; } = "Pending";
    public string? PostingJobId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;

    public Claim Claim { get; set; } = null!;
    public ClaimReserveComponent ReserveComponent { get; set; } = null!;
}
