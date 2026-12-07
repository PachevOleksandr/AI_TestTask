using ClaimsModule.Domain.Claims;
using Xunit;

namespace ClaimsModule.Tests.Domain;

public sealed class FnolValidationPolicyTests
{
    [Fact]
    public void Future_date_inactive_cause_and_short_description_are_critical()
    {
        var request = ValidRequest() with
        {
            LossDate = new DateOnly(2026, 3, 2),
            CauseCodeIsActive = false,
            LossDescription = "Too short"
        };

        var issues = FnolValidationPolicy.Validate(request);

        Assert.Equal(3, issues.Count(issue => issue.Severity == ValidationSeverities.Critical));
        Assert.Contains(issues, issue => issue.Code == FnolIssueCodes.LossDateInFuture);
        Assert.Contains(issues, issue => issue.Code == FnolIssueCodes.CauseOfLossInvalid);
        Assert.Contains(issues, issue => issue.Code == FnolIssueCodes.LossDescriptionTooShort);
    }

    [Fact]
    public void Out_of_period_policy_and_missing_risk_objects_are_warnings()
    {
        var request = ValidRequest() with
        {
            PolicyEffectiveDate = new DateOnly(2026, 3, 2),
            RiskObjectCount = 0
        };

        var issues = FnolValidationPolicy.Validate(request);

        Assert.All(issues, issue => Assert.Equal(ValidationSeverities.Warning, issue.Severity));
        Assert.Contains(issues, issue =>
            issue.Code == FnolIssueCodes.PolicyPeriodMismatch &&
            issue.Message == "Loss date is outside the policy effective period.");
        Assert.Contains(issues, issue => issue.Code == FnolIssueCodes.RiskObjectMissing);
    }

    [Fact]
    public void Missing_policy_produces_warning_and_does_not_add_policy_period_warning()
    {
        var issues = FnolValidationPolicy.Validate(ValidRequest() with { HasPolicy = false });

        Assert.Contains(issues, issue => issue.Code == FnolIssueCodes.PolicyUnknown);
        Assert.DoesNotContain(issues, issue => issue.Code == FnolIssueCodes.PolicyPeriodMismatch);
    }

    [Fact]
    public void Description_at_the_minimum_length_is_valid()
    {
        var issues = FnolValidationPolicy.Validate(ValidRequest() with
        {
            LossDescription = "12345678901234567890"
        });

        Assert.DoesNotContain(issues, issue => issue.Code == FnolIssueCodes.LossDescriptionTooShort);
    }

    [Fact]
    public void Missing_claimant_is_a_critical_fnol_issue()
    {
        var issues = FnolValidationPolicy.Validate(ValidRequest() with { HasClaimant = false });

        Assert.Contains(issues, issue =>
            issue.Code == FnolIssueCodes.ClaimantMissing && issue.Severity == ValidationSeverities.Critical);
    }

    private static FnolValidationRequest ValidRequest() => new()
    {
        LossDate = new DateOnly(2026, 3, 1),
        Today = new DateOnly(2026, 3, 1),
        CauseCodeIsActive = true,
        LossDescription = "A sufficiently detailed loss description.",
        HasPolicy = true,
        PolicyEffectiveDate = new DateOnly(2026, 1, 1),
        PolicyExpirationDate = new DateOnly(2026, 12, 31),
        RiskObjectCount = 1,
        HasClaimant = true
    };
}
