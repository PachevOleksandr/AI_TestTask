using ClaimsModule.Domain.Claims;
using Xunit;

namespace ClaimsModule.Tests.Domain;

public sealed class ReserveTransactionLedgerTests
{
    [Fact]
    public void Latest_event_per_transaction_controls_balance_independent_of_posting_state()
    {
        var approvedTransaction = Guid.NewGuid();
        var pendingTransaction = Guid.NewGuid();
        var rejectedTransaction = Guid.NewGuid();
        var events = new[]
        {
            Event(approvedTransaction, 1, 200m, "PendingApproval"),
            Event(approvedTransaction, 2, 200m, "Approved"),
            Event(pendingTransaction, 3, 500m, "PendingApproval"),
            Event(rejectedTransaction, 4, -50m, "PendingApproval"),
            Event(rejectedTransaction, 5, -50m, "Rejected")
        };

        var current = ReserveTransactionLedger.GetLatestEvents(events);

        Assert.Equal(3, current.Count);
        Assert.Equal("Approved", current.Single(value => value.ReserveTransactionId == approvedTransaction).Status);
        Assert.Equal("PendingApproval", current.Single(value => value.ReserveTransactionId == pendingTransaction).Status);
        Assert.Equal("Rejected", current.Single(value => value.ReserveTransactionId == rejectedTransaction).Status);
        Assert.Equal(200m, ReserveTransactionLedger.GetApprovedBalance(current));
        Assert.Equal(500m, ReserveTransactionLedger.GetPendingAmount(current));
    }

    private static ReserveHistory Event(Guid transactionId, int sequence, decimal amount, string status) => new()
    {
        ReserveTransactionId = transactionId,
        ChangeSequence = sequence,
        Amount = amount,
        Status = status
    };
}
