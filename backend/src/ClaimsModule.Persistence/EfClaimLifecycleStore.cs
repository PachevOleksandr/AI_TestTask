using System.Data;
using System.Text.Json;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Claims;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence;

public sealed class EfClaimLifecycleStore(
    ClaimsDbContext dbContext,
    IAuditLogService auditLogService) : IClaimLifecycleStore
{
    public async Task<ValidClaimStatusTransitionsDto> GetValidNextStatusesAsync(
        Guid claimId, string actorRole, CancellationToken cancellationToken)
    {
        var claim = await dbContext.Claims.AsNoTracking().SingleOrDefaultAsync(
            value => value.Id == claimId, cancellationToken) ?? throw new KeyNotFoundException();
        var transitions = await dbContext.ClaimStatusTransitions.AsNoTracking().ToListAsync(cancellationToken);
        return new ValidClaimStatusTransitionsDto(
            claim.Id,
            claim.Status,
            ClaimTransitionPolicy.GetValidNextStatuses(transitions, claim.Status, actorRole));
    }

    public Task<TransitionClaimStatusResult> TransitionAsync(
        TransitionClaimStatusCommand command,
        Guid actorId,
        string actorRole,
        CancellationToken cancellationToken) => ExecuteInTransactionAsync(
            () => TransitionCoreAsync(command, actorId, actorRole, cancellationToken), cancellationToken);

    private async Task<TransitionClaimStatusResult> TransitionCoreAsync(
        TransitionClaimStatusCommand command,
        Guid actorId,
        string actorRole,
        CancellationToken cancellationToken)
    {
        var claim = await dbContext.Claims.SingleOrDefaultAsync(
            value => value.Id == command.ClaimId, cancellationToken) ?? throw new KeyNotFoundException();
        var transitions = await dbContext.ClaimStatusTransitions.AsNoTracking().ToListAsync(cancellationToken);
        var roleValidNextStatuses = ClaimTransitionPolicy.GetValidNextStatuses(transitions, claim.Status, actorRole);
        var statusTransitions = transitions.Where(value =>
            string.Equals(value.FromStatus, claim.Status, StringComparison.OrdinalIgnoreCase)).ToArray();
        var requestedTransition = statusTransitions.FirstOrDefault(value =>
            string.Equals(value.ToStatus, command.ToStatus, StringComparison.OrdinalIgnoreCase));

        if (requestedTransition is null)
        {
            throw WorkflowFailure(
                $"Transition from {claim.Status} to {command.ToStatus} is not allowed.",
                roleValidNextStatuses);
        }

        if (!ClaimTransitionPolicy.IsRoleAllowed(requestedTransition.RequiredPermission, actorRole))
        {
            throw new UnauthorizedAccessException("The current role cannot perform this claim status transition.");
        }

        var hasClaimant = await dbContext.ClaimParties.AnyAsync(value =>
            value.ClaimId == claim.Id && value.Role.ToUpper() == "CLAIMANT", cancellationToken);
        var unresolvedCritical = await dbContext.ClaimValidationIssues.AnyAsync(value =>
            value.ClaimId == claim.Id && value.Severity == "Critical" && !value.IsResolved, cancellationToken);
        var unacknowledgedPolicyWarning = await dbContext.ClaimValidationIssues.AnyAsync(value =>
            value.ClaimId == claim.Id && value.Code == FnolIssueCodes.PolicyPeriodMismatch &&
            value.Severity == "Warning" && value.AcknowledgedAt == null, cancellationToken);
        var reserveHistory = await dbContext.ReserveHistoryEntries.AsNoTracking()
            .Where(value => value.ClaimId == claim.Id)
            .Select(value => new { value.ReserveTransactionId, value.ChangeSequence, value.Status })
            .ToListAsync(cancellationToken);
        var currentReserveStatuses = reserveHistory
            .GroupBy(value => value.ReserveTransactionId)
            .Select(group => group.MaxBy(value => value.ChangeSequence)!.Status)
            .ToArray();
        var hasApprovedReserve = currentReserveStatuses.Contains("Approved", StringComparer.OrdinalIgnoreCase);
        var hasPendingApproval = currentReserveStatuses.Contains("PendingApproval", StringComparer.OrdinalIgnoreCase);
        var hasPositiveCurrentReserve = await dbContext.ClaimReserveComponents.AnyAsync(value =>
            value.ClaimId == claim.Id && value.CurrentAmount > 0, cancellationToken);

        var policyResult = ClaimLifecyclePolicy.Evaluate(claim.Status, command.ToStatus, new ClaimLifecycleFacts(
            hasClaimant,
            unresolvedCritical,
            unacknowledgedPolicyWarning,
            hasApprovedReserve,
            command.LiabilityDetermined,
            hasPendingApproval,
            hasPositiveCurrentReserve,
            command.ConfirmOpenReserves,
            command.JustificationNote,
            command.ReasonCode));
        if (!policyResult.CanTransition)
        {
            throw WorkflowFailure(
                "The requested claim status transition is blocked by business conditions.",
                roleValidNextStatuses,
                policyResult.Blockers);
        }

        var oldStatus = claim.Status;
        var finalStatus = string.Equals(command.ToStatus, "Reopened", StringComparison.OrdinalIgnoreCase)
            ? CompleteReopen(transitions, oldStatus)
            : requestedTransition.ToStatus;
        claim.Status = finalStatus;

        var eventType = command.ToStatus.ToUpperInvariant() switch
        {
            "REOPENED" => "CLAIM_REOPENED",
            "CLOSED" => "CLAIM_CLOSED",
            _ => "STATUS_CHANGED"
        };
        var auditData = JsonSerializer.Serialize(new
        {
            fromStatus = oldStatus,
            requestedStatus = requestedTransition.ToStatus,
            status = finalStatus,
            reasonCode = command.ReasonCode,
            command.LiabilityDetermined,
            command.ConfirmOpenReserves,
            justificationNote = command.JustificationNote
        });
        await auditLogService.AddAsync(new ClaimAuditEvent(
            claim.Id,
            eventType,
            eventType switch
            {
                "CLAIM_REOPENED" => "Claim reopened.",
                "CLAIM_CLOSED" => "Claim closed.",
                _ => $"Claim status changed from {oldStatus} to {finalStatus}."
            },
            actorId,
            OldValues: JsonSerializer.Serialize(new { status = oldStatus }),
            NewValues: auditData), cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new TransitionClaimStatusResult(
            claim.Id,
            claim.Status,
            ClaimTransitionPolicy.GetValidNextStatuses(transitions, claim.Status, actorRole));
    }

    private static string CompleteReopen(
        IReadOnlyCollection<ClaimStatusTransition> transitions, string currentStatus)
    {
        var immediateTransition = transitions.FirstOrDefault(value =>
            string.Equals(value.FromStatus, "Reopened", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(value.ToStatus, "Open", StringComparison.OrdinalIgnoreCase) &&
            ClaimTransitionPolicy.IsRoleAllowed(value.RequiredPermission, "system"));
        if (immediateTransition is null || !string.Equals(currentStatus, "Closed", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The configured immediate reopen transition is unavailable.");
        }

        return immediateTransition.ToStatus;
    }

    private static ClaimWorkflowValidationException WorkflowFailure(
        string message,
        IReadOnlyList<string> validNextStatuses,
        IReadOnlyList<string>? blockers = null)
    {
        var failures = (blockers ?? []).Count == 0
            ? [new ValidationFailure("toStatus", message)]
            : blockers!.Select(blocker => new ValidationFailure("blockers", blocker)).ToArray();
        return new ClaimWorkflowValidationException(failures, validNextStatuses, blockers);
    }

    private async Task<T> ExecuteInTransactionAsync<T>(
        Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is not null || !dbContext.Database.IsRelational())
        {
            return await operation();
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var result = await operation();
            await transaction.CommitAsync(cancellationToken);
            return result;
        });
    }
}
