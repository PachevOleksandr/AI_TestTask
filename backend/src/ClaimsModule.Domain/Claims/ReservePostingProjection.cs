using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed class ReservePostingProjection : AuditableEntity
{
    public Guid ReserveHistoryId { get; set; }
    public string PostingStatus { get; set; } = "Pending";
    public string? PostingJobId { get; set; }
    public string? DebitAccount { get; set; }
    public string? CreditAccount { get; set; }
    public decimal? PostedAmount { get; set; }
    public string? FailureDetails { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
