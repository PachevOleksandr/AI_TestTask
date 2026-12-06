using ClaimsModule.Domain.Claims;
using Xunit;

namespace ClaimsModule.Tests.Domain;

public sealed class ClaimClosurePolicyTests
{
    [Fact]
    public void Opening_requires_a_claimant_and_no_unresolved_critical_issue()
    {
        var noClaimant = ClaimOpeningPolicy.Evaluate(new ClaimOpeningFacts(
            HasClaimant: false,
            HasUnresolvedCriticalIssue: false,
            HasUnacknowledgedPolicyPeriodWarning: false));
        var criticalIssue = ClaimOpeningPolicy.Evaluate(new ClaimOpeningFacts(
            HasClaimant: true,
            HasUnresolvedCriticalIssue: true,
            HasUnacknowledgedPolicyPeriodWarning: false));

        Assert.Contains(ClaimOpeningBlockers.ClaimantRequired, noClaimant.Blockers);
        Assert.Contains(ClaimOpeningBlockers.UnresolvedCriticalIssue, criticalIssue.Blockers);
    }

    [Fact]
    public void Opening_requires_acknowledgement_only_for_policy_period_warning()
    {
        var periodWarning = ClaimOpeningPolicy.Evaluate(new ClaimOpeningFacts(
            HasClaimant: true,
            HasUnresolvedCriticalIssue: false,
            HasUnacknowledgedPolicyPeriodWarning: true));
        var noPeriodWarning = ClaimOpeningPolicy.Evaluate(new ClaimOpeningFacts(
            HasClaimant: true,
            HasUnresolvedCriticalIssue: false,
            HasUnacknowledgedPolicyPeriodWarning: false));

        Assert.Contains(ClaimOpeningBlockers.PolicyPeriodWarningAcknowledgementRequired, periodWarning.Blockers);
        Assert.True(noPeriodWarning.CanOpen);
    }

    [Fact]
    public void Pending_approval_critical_issue_or_missing_claimant_blocks_closure()
    {
        var result = ClaimClosurePolicy.Evaluate(new ClaimClosureFacts(
            HasPendingApproval: true,
            HasUnresolvedCriticalIssue: true,
            HasClaimant: false,
            HasPositiveCurrentReserve: false,
            ConfirmOpenReserves: false,
            JustificationNote: null));

        Assert.False(result.CanClose);
        Assert.Contains(ClaimClosureBlockers.PendingApproval, result.Blockers);
        Assert.Contains(ClaimClosureBlockers.UnresolvedCriticalIssue, result.Blockers);
        Assert.Contains(ClaimClosureBlockers.ClaimantRequired, result.Blockers);
    }

    [Fact]
    public void Positive_open_reserve_requires_confirmation_and_justification()
    {
        var result = ClaimClosurePolicy.Evaluate(new ClaimClosureFacts(
            HasPendingApproval: false,
            HasUnresolvedCriticalIssue: false,
            HasClaimant: true,
            HasPositiveCurrentReserve: true,
            ConfirmOpenReserves: false,
            JustificationNote: null));

        Assert.False(result.CanClose);
        Assert.Contains(ClaimClosureBlockers.OpenReserveConfirmationRequired, result.Blockers);
        Assert.Contains(ClaimClosureBlockers.OpenReserveJustificationRequired, result.Blockers);
    }

    [Fact]
    public void Closure_is_allowed_when_all_blockers_are_clear_and_open_reserve_is_confirmed()
    {
        var result = ClaimClosurePolicy.Evaluate(new ClaimClosureFacts(
            HasPendingApproval: false,
            HasUnresolvedCriticalIssue: false,
            HasClaimant: true,
            HasPositiveCurrentReserve: true,
            ConfirmOpenReserves: true,
            JustificationNote: "Outstanding recovery remains under review."));

        Assert.True(result.CanClose);
        Assert.Empty(result.Blockers);
    }

    [Fact]
    public void Removing_the_final_claimant_is_not_allowed()
    {
        Assert.False(ClaimPartyPolicy.CanRemoveParty("Claimant", activeClaimantCount: 1));
        Assert.True(ClaimPartyPolicy.CanRemoveParty("Claimant", activeClaimantCount: 2));
        Assert.True(ClaimPartyPolicy.CanRemoveParty("Witness", activeClaimantCount: 1));
    }
}
