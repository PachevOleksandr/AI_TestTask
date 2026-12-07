namespace ClaimsModule.Domain.Claims;

public static class ReserveTransactionLedger
{
    public static IReadOnlyList<ReserveHistory> GetLatestEvents(IEnumerable<ReserveHistory> history) =>
        history
            .GroupBy(entry => entry.ReserveTransactionId)
            .Select(group => group
                .OrderByDescending(entry => entry.ChangeSequence)
                .ThenByDescending(entry => entry.CreatedAt)
                .ThenByDescending(entry => entry.Id)
                .First())
            .ToArray();

    public static decimal GetApprovedBalance(IEnumerable<ReserveHistory> latestEvents) =>
        latestEvents
            .Where(entry => string.Equals(entry.Status, "Approved", StringComparison.OrdinalIgnoreCase))
            .Sum(entry => entry.Amount);

    public static decimal GetPendingAmount(IEnumerable<ReserveHistory> latestEvents) =>
        latestEvents
            .Where(entry => string.Equals(entry.Status, "PendingApproval", StringComparison.OrdinalIgnoreCase))
            .Sum(entry => entry.Amount);
}
