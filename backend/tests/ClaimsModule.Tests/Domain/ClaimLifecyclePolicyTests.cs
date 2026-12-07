using ClaimsModule.Domain.Claims;
using Xunit;

namespace ClaimsModule.Tests.Domain;

public sealed class ClaimLifecyclePolicyTests
{
    [Fact]
    public void Draft_to_open_uses_opening_blockers_including_policy_period_acknowledgement()
    {
        var result = ClaimLifecyclePolicy.Evaluate("Draft", "Open", Facts(
            hasClaimant: true, unresolvedCritical: false, unacknowledgedPolicyWarning: true));

        Assert.Contains(ClaimOpeningBlockers.PolicyPeriodWarningAcknowledgementRequired, result.Blockers);
    }

    [Fact]
    public void Pending_payment_requires_approved_reserve_and_liability_when_investigation_is_complete()
    {
        var noReserve = ClaimLifecyclePolicy.Evaluate("Open", "PendingPayment", Facts(hasApprovedReserve: false));
        var liability = ClaimLifecyclePolicy.Evaluate("UnderInvestigation", "PendingPayment", Facts(
            hasApprovedReserve: true, liabilityDetermined: false));

        Assert.Contains(ClaimLifecycleBlockers.ApprovedReserveRequired, noReserve.Blockers);
        Assert.Contains(ClaimLifecycleBlockers.LiabilityMustBeDetermined, liability.Blockers);
    }

    [Theory]
    [InlineData("Open", "Withdrawn")]
    [InlineData("UnderInvestigation", "Withdrawn")]
    [InlineData("Closed", "Reopened")]
    public void Withdrawal_and_reopen_require_reason_code(string current, string target)
    {
        var result = ClaimLifecyclePolicy.Evaluate(current, target, Facts(reasonCode: " "));

        Assert.Contains(ClaimLifecycleBlockers.ReasonCodeRequired, result.Blockers);
    }

    [Fact]
    public void Closing_runs_all_closure_checks()
    {
        var result = ClaimLifecyclePolicy.Evaluate("Open", "Closed", Facts(
            hasClaimant: false, unresolvedCritical: true, hasPendingApproval: true));

        Assert.Contains(ClaimClosureBlockers.PendingApproval, result.Blockers);
        Assert.Contains(ClaimClosureBlockers.UnresolvedCriticalIssue, result.Blockers);
        Assert.Contains(ClaimClosureBlockers.ClaimantRequired, result.Blockers);
    }

    private static ClaimLifecycleFacts Facts(
        bool hasClaimant = true,
        bool unresolvedCritical = false,
        bool unacknowledgedPolicyWarning = false,
        bool hasApprovedReserve = true,
        bool liabilityDetermined = true,
        bool hasPendingApproval = false,
        bool hasPositiveCurrentReserve = false,
        bool confirmOpenReserves = false,
        string? justificationNote = null,
        string? reasonCode = "VALID") => new(
            hasClaimant,
            unresolvedCritical,
            unacknowledgedPolicyWarning,
            hasApprovedReserve,
            liabilityDetermined,
            hasPendingApproval,
            hasPositiveCurrentReserve,
            confirmOpenReserves,
            justificationNote,
            reasonCode);
}
