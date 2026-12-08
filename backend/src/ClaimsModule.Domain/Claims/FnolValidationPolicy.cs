namespace ClaimsModule.Domain.Claims;

public static class ValidationSeverities
{
    public const string Critical = "Critical";
    public const string Warning = "Warning";
}

public static class FnolIssueCodes
{
    public const string LossDateInFuture = "LOSS_DATE_IN_FUTURE";
    public const string CauseOfLossInvalid = "CAUSE_OF_LOSS_INVALID";
    public const string LossDescriptionTooShort = "LOSS_DESCRIPTION_TOO_SHORT";
    public const string PolicyPeriodMismatch = "POLICY_PERIOD_MISMATCH";
    public const string PolicyUnknown = "POLICY_UNKNOWN";
    public const string RiskObjectMissing = "RISK_OBJECT_MISSING";
    public const string ClaimantMissing = "CLAIMANT_MISSING";

    public static bool IsSupported(string code) => code is
        LossDateInFuture or CauseOfLossInvalid or LossDescriptionTooShort or PolicyPeriodMismatch or
        PolicyUnknown or RiskObjectMissing or ClaimantMissing;
}

public sealed record FnolValidationIssue(string Code, string Severity, string Message);

public sealed record FnolValidationRequest
{
    public DateOnly LossDate { get; init; }
    public DateOnly Today { get; init; }
    public bool CauseCodeIsActive { get; init; }
    public string? LossDescription { get; init; }
    public bool HasPolicy { get; init; }
    public DateOnly? PolicyEffectiveDate { get; init; }
    public DateOnly? PolicyExpirationDate { get; init; }
    public int RiskObjectCount { get; init; }
    public bool HasClaimant { get; init; }
}

public static class FnolValidationPolicy
{
    private const int MinimumDescriptionLength = 20;

    public static IReadOnlyList<FnolValidationIssue> Validate(FnolValidationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var issues = new List<FnolValidationIssue>();
        if (request.LossDate > request.Today)
        {
            issues.Add(new FnolValidationIssue(
                FnolIssueCodes.LossDateInFuture,
                ValidationSeverities.Critical,
                "Loss date cannot be in the future."));
        }

        if (!request.CauseCodeIsActive)
        {
            issues.Add(new FnolValidationIssue(
                FnolIssueCodes.CauseOfLossInvalid,
                ValidationSeverities.Critical,
                "Cause-of-loss code must exist and be active."));
        }

        if (string.IsNullOrWhiteSpace(request.LossDescription) ||
            request.LossDescription.Trim().Length < MinimumDescriptionLength)
        {
            issues.Add(new FnolValidationIssue(
                FnolIssueCodes.LossDescriptionTooShort,
                ValidationSeverities.Critical,
                $"Loss description must be at least {MinimumDescriptionLength} characters."));
        }

        if (!request.HasPolicy)
        {
            issues.Add(new FnolValidationIssue(
                FnolIssueCodes.PolicyUnknown,
                ValidationSeverities.Warning,
                "No policy is linked to the claim."));
        }
        else if (request.PolicyEffectiveDate is { } effectiveDate &&
                 request.PolicyExpirationDate is { } expirationDate &&
                 (request.LossDate < effectiveDate || request.LossDate > expirationDate))
        {
            issues.Add(new FnolValidationIssue(
                FnolIssueCodes.PolicyPeriodMismatch,
                ValidationSeverities.Warning,
                "Loss date is outside the policy effective period."));
        }

        if (request.RiskObjectCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Risk object count cannot be negative.");
        }

        if (request.RiskObjectCount == 0)
        {
            issues.Add(new FnolValidationIssue(
                FnolIssueCodes.RiskObjectMissing,
                ValidationSeverities.Warning,
                "No risk objects were supplied."));
        }

        if (!request.HasClaimant)
        {
            issues.Add(new FnolValidationIssue(
                FnolIssueCodes.ClaimantMissing,
                ValidationSeverities.Critical,
                "At least one Claimant is required before opening the claim."));
        }

        return issues;
    }
}
