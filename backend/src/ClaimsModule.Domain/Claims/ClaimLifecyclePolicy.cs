namespace ClaimsModule.Domain.Claims;

public sealed record ClaimLifecycleFacts(
    bool HasClaimant,
    bool HasUnresolvedCriticalIssue,
    bool HasUnacknowledgedPolicyPeriodWarning,
    bool HasApprovedReserve,
    bool LiabilityDetermined,
    bool HasPendingApproval,
    bool HasPositiveCurrentReserve,
    bool ConfirmOpenReserves,
    string? JustificationNote,
    string? ReasonCode);

public static class ClaimLifecycleBlockers
{
    public const string ApprovedReserveRequired = "APPROVED_RESERVE_REQUIRED";
    public const string LiabilityMustBeDetermined = "LIABILITY_MUST_BE_DETERMINED";
    public const string ReasonCodeRequired = "REASON_CODE_REQUIRED";
}

public sealed record ClaimLifecycleResult(IReadOnlyList<string> Blockers)
{
    public bool CanTransition => Blockers.Count == 0;
}

public static class ClaimLifecyclePolicy
{
    public static ClaimLifecycleResult Evaluate(string currentStatus, string targetStatus, ClaimLifecycleFacts facts)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currentStatus);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetStatus);
        ArgumentNullException.ThrowIfNull(facts);

        var blockers = new List<string>();
        if (Matches(currentStatus, "Draft") && Matches(targetStatus, "Open"))
        {
            blockers.AddRange(ClaimOpeningPolicy.Evaluate(new ClaimOpeningFacts(
                facts.HasClaimant, facts.HasUnresolvedCriticalIssue, facts.HasUnacknowledgedPolicyPeriodWarning)).Blockers);
        }

        if ((Matches(currentStatus, "Open") || Matches(currentStatus, "UnderInvestigation")) &&
            Matches(targetStatus, "PendingPayment"))
        {
            if (!facts.HasApprovedReserve)
            {
                blockers.Add(ClaimLifecycleBlockers.ApprovedReserveRequired);
            }

            if (Matches(currentStatus, "UnderInvestigation") && !facts.LiabilityDetermined)
            {
                blockers.Add(ClaimLifecycleBlockers.LiabilityMustBeDetermined);
            }
        }

        if (Matches(targetStatus, "Closed"))
        {
            blockers.AddRange(ClaimClosurePolicy.Evaluate(new ClaimClosureFacts(
                facts.HasPendingApproval,
                facts.HasUnresolvedCriticalIssue,
                facts.HasClaimant,
                facts.HasPositiveCurrentReserve,
                facts.ConfirmOpenReserves,
                facts.JustificationNote)).Blockers);
        }

        if ((Matches(targetStatus, "Withdrawn") || Matches(currentStatus, "Closed") && Matches(targetStatus, "Reopened")) &&
            string.IsNullOrWhiteSpace(facts.ReasonCode))
        {
            blockers.Add(ClaimLifecycleBlockers.ReasonCodeRequired);
        }

        return new ClaimLifecycleResult(blockers.Distinct(StringComparer.Ordinal).ToArray());
    }

    private static bool Matches(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
