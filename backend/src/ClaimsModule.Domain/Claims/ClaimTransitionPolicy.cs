namespace ClaimsModule.Domain.Claims;

public static class ClaimTransitionPolicy
{
    public static IReadOnlyList<string> GetValidNextStatuses(
        IEnumerable<ClaimStatusTransition> transitions,
        string currentStatus,
        string actorRole)
    {
        ArgumentNullException.ThrowIfNull(transitions);
        ArgumentException.ThrowIfNullOrWhiteSpace(currentStatus);
        ArgumentException.ThrowIfNullOrWhiteSpace(actorRole);

        return transitions
            .Where(transition =>
                string.Equals(transition.FromStatus, currentStatus, StringComparison.OrdinalIgnoreCase) &&
                IsRoleAllowed(transition.RequiredPermission, actorRole))
            .Select(transition => transition.ToStatus)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(status => status, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static bool IsRoleAllowed(string requiredPermissions, string actorRole)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requiredPermissions);
        ArgumentException.ThrowIfNullOrWhiteSpace(actorRole);

        return requiredPermissions
            .Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Contains(actorRole, StringComparer.OrdinalIgnoreCase);
    }
}
