namespace ClaimsModule.Domain.Claims;

public static class ReserveComponents
{
    public const string Indemnity = "Indemnity";
    public const string Expense = "Expense";
    public const string Alae = "ALAE";
    public const string SubrogationRecoverable = "SubrogationRecoverable";

    public static string Normalize(string component) => component.Trim().ToLowerInvariant() switch
    {
        "indemnity" => Indemnity,
        "expense" => Expense,
        "alae" => Alae,
        "subrogationrecoverable" => SubrogationRecoverable,
        _ => component.Trim()
    };
}

public static class ReserveAuthorityRoles
{
    public const string Handler = "handler";
    public const string Supervisor = "supervisor";
    public const string Manager = "manager";
}

public static class ReserveApprovalBlockers
{
    public const string SelfApproval = "SELF_APPROVAL_NOT_PERMITTED";
    public const string InvalidTransaction = "INVALID_RESERVE_TRANSACTION";
    public const string ApprovalNotRequired = "APPROVAL_NOT_REQUIRED";
    public const string InsufficientAuthority = "INSUFFICIENT_RESERVE_AUTHORITY";
}

public static class ReserveTransactionErrors
{
    public const string InvalidComponent = "INVALID_RESERVE_COMPONENT";
    public const string NegativeAmountNotAllowed = "NEGATIVE_RESERVE_NOT_ALLOWED";
    public const string AmountOutOfRange = "RESERVE_AMOUNT_OUT_OF_RANGE";
    public const string AmountPrecision = "RESERVE_AMOUNT_PRECISION";
}

public static class ReserveAggregateBlockers
{
    public const string ManagerOverrideRequired = "MANAGER_OVERRIDE_REQUIRED";
}

public sealed record ReserveTransactionEvaluation(
    bool IsValid,
    string RequiredRole,
    bool AutoApproved,
    string? ErrorCode = null);

public sealed record ReserveApprovalEvaluation(bool IsAllowed, string? Blocker = null);

public sealed record ReserveAggregateEvaluation(
    bool LimitExceeded,
    bool IsAllowed,
    decimal ProjectedTotal,
    string? Blocker = null);

public static class ReserveTransactionPolicy
{
    private const decimal HandlerAuthorityLimit = 10_000m;
    private const decimal SupervisorAuthorityLimit = 100_000m;
    private const decimal MaximumSqlAmount = 999_999_999_999_999.9999m;

    public static ReserveTransactionEvaluation Evaluate(string component, decimal amount)
    {
        component = ReserveComponents.Normalize(component);
        if (!IsSupportedComponent(component))
        {
            return new ReserveTransactionEvaluation(false, string.Empty, false, ReserveTransactionErrors.InvalidComponent);
        }

        if (amount < -MaximumSqlAmount || amount > MaximumSqlAmount)
        {
            return new ReserveTransactionEvaluation(false, string.Empty, false, ReserveTransactionErrors.AmountOutOfRange);
        }

        if (decimal.Round(amount, 4) != amount)
        {
            return new ReserveTransactionEvaluation(false, string.Empty, false, ReserveTransactionErrors.AmountPrecision);
        }

        if (amount < 0 && !string.Equals(component, ReserveComponents.SubrogationRecoverable, StringComparison.Ordinal))
        {
            return new ReserveTransactionEvaluation(false, string.Empty, false, ReserveTransactionErrors.NegativeAmountNotAllowed);
        }

        var authorityAmount = Math.Abs(amount);
        if (authorityAmount <= HandlerAuthorityLimit)
        {
            return new ReserveTransactionEvaluation(true, ReserveAuthorityRoles.Handler, true);
        }

        if (authorityAmount <= SupervisorAuthorityLimit)
        {
            return new ReserveTransactionEvaluation(true, ReserveAuthorityRoles.Supervisor, false);
        }

        return new ReserveTransactionEvaluation(true, ReserveAuthorityRoles.Manager, false);
    }

    private static bool IsSupportedComponent(string component) => component is
        ReserveComponents.Indemnity or
        ReserveComponents.Expense or
        ReserveComponents.Alae or
        ReserveComponents.SubrogationRecoverable;
}

public static class ReserveApprovalPolicy
{
    public static ReserveApprovalEvaluation Evaluate(
        Guid submitterId,
        Guid approverId,
        string approverRole,
        string component,
        decimal amount)
    {
        if (submitterId == approverId)
        {
            return new ReserveApprovalEvaluation(false, ReserveApprovalBlockers.SelfApproval);
        }

        var transaction = ReserveTransactionPolicy.Evaluate(component, amount);
        if (!transaction.IsValid)
        {
            return new ReserveApprovalEvaluation(false, ReserveApprovalBlockers.InvalidTransaction);
        }

        if (transaction.AutoApproved)
        {
            return new ReserveApprovalEvaluation(false, ReserveApprovalBlockers.ApprovalNotRequired);
        }

        var roleCanApprove = transaction.RequiredRole switch
        {
            ReserveAuthorityRoles.Supervisor =>
                IsRole(approverRole, ReserveAuthorityRoles.Supervisor) || IsRole(approverRole, ReserveAuthorityRoles.Manager),
            ReserveAuthorityRoles.Manager => IsRole(approverRole, ReserveAuthorityRoles.Manager),
            _ => false
        };

        return roleCanApprove
            ? new ReserveApprovalEvaluation(true)
            : new ReserveApprovalEvaluation(false, ReserveApprovalBlockers.InsufficientAuthority);
    }

    private static bool IsRole(string actualRole, string expectedRole) =>
        string.Equals(actualRole, expectedRole, StringComparison.OrdinalIgnoreCase);
}

public static class ReserveAggregatePolicy
{
    public const decimal AggregateLimit = 10_000_000m;

    public static ReserveAggregateEvaluation Evaluate(
        decimal currentApprovedTotal,
        decimal transactionAmount,
        bool overrideEnabled,
        string? overrideSetByRole,
        string? overrideReason)
    {
        var projectedTotal = currentApprovedTotal + transactionAmount;
        var limitExceeded = projectedTotal > AggregateLimit;
        if (!limitExceeded)
        {
            return new ReserveAggregateEvaluation(false, true, projectedTotal);
        }

        var validOverride = overrideEnabled &&
            string.Equals(overrideSetByRole, ReserveAuthorityRoles.Manager, StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(overrideReason);

        return validOverride
            ? new ReserveAggregateEvaluation(true, true, projectedTotal)
            : new ReserveAggregateEvaluation(
                true,
                false,
                projectedTotal,
                ReserveAggregateBlockers.ManagerOverrideRequired);
    }
}
