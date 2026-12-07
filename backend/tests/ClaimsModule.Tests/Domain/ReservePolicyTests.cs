using ClaimsModule.Domain.Claims;
using Xunit;

namespace ClaimsModule.Tests.Domain;

public sealed class ReservePolicyTests
{
    [Theory]
    [InlineData(10_000, ReserveAuthorityRoles.Handler, true)]
    [InlineData(10_000.01, ReserveAuthorityRoles.Supervisor, false)]
    [InlineData(100_000, ReserveAuthorityRoles.Supervisor, false)]
    [InlineData(100_000.01, ReserveAuthorityRoles.Manager, false)]
    public void Authority_uses_transaction_thresholds(decimal amount, string role, bool autoApproved)
    {
        var result = ReserveTransactionPolicy.Evaluate(ReserveComponents.Indemnity, amount);

        Assert.True(result.IsValid);
        Assert.Equal(role, result.RequiredRole);
        Assert.Equal(autoApproved, result.AutoApproved);
    }

    [Fact]
    public void Negative_recovery_uses_absolute_amount_but_other_components_reject_negative()
    {
        var recovery = ReserveTransactionPolicy.Evaluate(ReserveComponents.SubrogationRecoverable, -100_000.01m);
        var indemnity = ReserveTransactionPolicy.Evaluate(ReserveComponents.Indemnity, -1m);

        Assert.True(recovery.IsValid);
        Assert.Equal(ReserveAuthorityRoles.Manager, recovery.RequiredRole);
        Assert.False(indemnity.IsValid);
    }

    [Fact]
    public void Amount_outside_decimal_19_4_range_is_rejected_before_authority_calculation()
    {
        var result = ReserveTransactionPolicy.Evaluate(ReserveComponents.Indemnity, decimal.MaxValue);

        Assert.False(result.IsValid);
        Assert.Equal(ReserveTransactionErrors.AmountOutOfRange, result.ErrorCode);
    }

    [Fact]
    public void Maximum_decimal_19_4_amount_is_accepted_for_manager_authority()
    {
        var result = ReserveTransactionPolicy.Evaluate(
            ReserveComponents.Indemnity,
            999_999_999_999_999.9999m);

        Assert.True(result.IsValid);
        Assert.Equal(ReserveAuthorityRoles.Manager, result.RequiredRole);
    }

    [Fact]
    public void Amount_with_more_than_four_decimal_places_is_rejected_without_rounding()
    {
        var result = ReserveTransactionPolicy.Evaluate(ReserveComponents.Indemnity, 1.00001m);

        Assert.False(result.IsValid);
        Assert.Equal(ReserveTransactionErrors.AmountPrecision, result.ErrorCode);
    }

    [Fact]
    public void Submitter_cannot_approve_their_own_reserve()
    {
        var userId = Guid.NewGuid();

        var result = ReserveApprovalPolicy.Evaluate(
            userId,
            userId,
            ReserveAuthorityRoles.Manager,
            ReserveComponents.Indemnity,
            50_000m);

        Assert.False(result.IsAllowed);
        Assert.Equal(ReserveApprovalBlockers.SelfApproval, result.Blocker);
    }

    [Theory]
    [InlineData(100_000, ReserveAuthorityRoles.Supervisor, true)]
    [InlineData(100_000.01, ReserveAuthorityRoles.Supervisor, false)]
    [InlineData(100_000.01, ReserveAuthorityRoles.Manager, true)]
    public void Approval_role_must_cover_the_transaction_authority(decimal amount, string role, bool allowed)
    {
        var result = ReserveApprovalPolicy.Evaluate(
            Guid.NewGuid(),
            Guid.NewGuid(),
            role,
            ReserveComponents.Expense,
            amount);

        Assert.Equal(allowed, result.IsAllowed);
    }

    [Fact]
    public void Aggregate_limit_blocks_crossing_without_manager_override_and_reason()
    {
        var result = ReserveAggregatePolicy.Evaluate(
            9_000_000m,
            1_000_000.01m,
            overrideEnabled: false,
            overrideSetByRole: null,
            overrideReason: null);

        Assert.True(result.LimitExceeded);
        Assert.False(result.IsAllowed);
        Assert.Equal(ReserveAggregateBlockers.ManagerOverrideRequired, result.Blocker);
    }

    [Fact]
    public void Aggregate_override_allows_crossing_only_when_manager_set_it_with_a_reason()
    {
        var allowed = ReserveAggregatePolicy.Evaluate(
            9_000_000m,
            1_000_000.01m,
            overrideEnabled: true,
            overrideSetByRole: ReserveAuthorityRoles.Manager,
            overrideReason: "Catastrophe exposure approved.");
        var wrongRole = ReserveAggregatePolicy.Evaluate(
            9_000_000m,
            1_000_000.01m,
            overrideEnabled: true,
            overrideSetByRole: ReserveAuthorityRoles.Supervisor,
            overrideReason: "Reason recorded.");
        var missingReason = ReserveAggregatePolicy.Evaluate(
            9_000_000m,
            1_000_000.01m,
            overrideEnabled: true,
            overrideSetByRole: ReserveAuthorityRoles.Manager,
            overrideReason: null);

        Assert.True(allowed.IsAllowed);
        Assert.False(wrongRole.IsAllowed);
        Assert.False(missingReason.IsAllowed);
    }

    [Fact]
    public void Aggregate_at_limit_does_not_require_override()
    {
        var result = ReserveAggregatePolicy.Evaluate(
            9_000_000m,
            1_000_000m,
            overrideEnabled: false,
            overrideSetByRole: null,
            overrideReason: null);

        Assert.False(result.LimitExceeded);
        Assert.True(result.IsAllowed);
    }
}
