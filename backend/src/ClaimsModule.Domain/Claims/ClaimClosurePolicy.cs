namespace ClaimsModule.Domain.Claims;

public sealed record ClaimClosureFacts(
    bool HasPendingApproval,
    bool HasUnresolvedCriticalIssue,
    bool HasClaimant,
    bool HasPositiveCurrentReserve,
    bool ConfirmOpenReserves,
    string? JustificationNote);

public static class ClaimClosureBlockers
{
    public const string PendingApproval = "PENDING_RESERVE_APPROVAL";
    public const string UnresolvedCriticalIssue = "UNRESOLVED_CRITICAL_ISSUE";
    public const string ClaimantRequired = "CLAIMANT_REQUIRED";
    public const string OpenReserveConfirmationRequired = "OPEN_RESERVE_CONFIRMATION_REQUIRED";
    public const string OpenReserveJustificationRequired = "OPEN_RESERVE_JUSTIFICATION_REQUIRED";
}

public sealed record ClaimClosureResult(IReadOnlyList<string> Blockers)
{
    public bool CanClose => Blockers.Count == 0;
}

public sealed record ClaimOpeningFacts(
    bool HasClaimant,
    bool HasUnresolvedCriticalIssue,
    bool HasUnacknowledgedPolicyPeriodWarning);

public static class ClaimOpeningBlockers
{
    public const string ClaimantRequired = "CLAIMANT_REQUIRED";
    public const string UnresolvedCriticalIssue = "UNRESOLVED_CRITICAL_ISSUE";
    public const string PolicyPeriodWarningAcknowledgementRequired = "POLICY_PERIOD_WARNING_ACKNOWLEDGEMENT_REQUIRED";
}

public sealed record ClaimOpeningResult(IReadOnlyList<string> Blockers)
{
    public bool CanOpen => Blockers.Count == 0;
}

public static class ClaimOpeningPolicy
{
    public static ClaimOpeningResult Evaluate(ClaimOpeningFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);

        var blockers = new List<string>();
        if (!facts.HasClaimant)
        {
            blockers.Add(ClaimOpeningBlockers.ClaimantRequired);
        }

        if (facts.HasUnresolvedCriticalIssue)
        {
            blockers.Add(ClaimOpeningBlockers.UnresolvedCriticalIssue);
        }

        if (facts.HasUnacknowledgedPolicyPeriodWarning)
        {
            blockers.Add(ClaimOpeningBlockers.PolicyPeriodWarningAcknowledgementRequired);
        }

        return new ClaimOpeningResult(blockers);
    }
}

public static class ClaimPartyPolicy
{
    public static bool CanRemoveParty(string role, int activeClaimantCount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        ArgumentOutOfRangeException.ThrowIfNegative(activeClaimantCount);

        return !string.Equals(role, "Claimant", StringComparison.OrdinalIgnoreCase) || activeClaimantCount > 1;
    }
}

public static class ClaimClosurePolicy
{
    public static ClaimClosureResult Evaluate(ClaimClosureFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);

        var blockers = new List<string>();
        if (facts.HasPendingApproval)
        {
            blockers.Add(ClaimClosureBlockers.PendingApproval);
        }

        if (facts.HasUnresolvedCriticalIssue)
        {
            blockers.Add(ClaimClosureBlockers.UnresolvedCriticalIssue);
        }

        if (!facts.HasClaimant)
        {
            blockers.Add(ClaimClosureBlockers.ClaimantRequired);
        }

        if (facts.HasPositiveCurrentReserve)
        {
            if (!facts.ConfirmOpenReserves)
            {
                blockers.Add(ClaimClosureBlockers.OpenReserveConfirmationRequired);
            }

            if (string.IsNullOrWhiteSpace(facts.JustificationNote))
            {
                blockers.Add(ClaimClosureBlockers.OpenReserveJustificationRequired);
            }
        }

        return new ClaimClosureResult(blockers);
    }
}
