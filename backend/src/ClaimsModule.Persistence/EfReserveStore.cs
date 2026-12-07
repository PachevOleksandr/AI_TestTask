using System.Data;
using System.Text.Json;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Claims;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence;

public sealed class EfReserveStore(
    ClaimsDbContext dbContext,
    IAuditLogService auditLogService) : IReserveStore
{
    public Task<ReserveCommandResult> CreateAsync(
        CreateReserveCommand command,
        Guid actorId,
        string actorRole,
        DateTimeOffset now,
        CancellationToken cancellationToken) => InTransactionAsync(
            () => CreateCoreAsync(command, actorId, actorRole, now, cancellationToken), cancellationToken);

    public Task<ReserveCommandResult> ApproveAsync(
        Guid claimId,
        Guid reserveId,
        Guid actorId,
        string actorRole,
        DateTimeOffset now,
        CancellationToken cancellationToken) => InTransactionAsync(
            () => DecideCoreAsync(claimId, reserveId, "Approved", null, actorId, actorRole, now, cancellationToken),
            cancellationToken);

    public Task<ReserveCommandResult> RejectAsync(
        Guid claimId,
        Guid reserveId,
        string reason,
        Guid actorId,
        string actorRole,
        DateTimeOffset now,
        CancellationToken cancellationToken) => InTransactionAsync(
            () => DecideCoreAsync(claimId, reserveId, "Rejected", reason, actorId, actorRole, now, cancellationToken),
            cancellationToken);

    public Task<ReserveCommandResult> RetractAsync(
        Guid claimId,
        Guid reserveId,
        Guid actorId,
        DateTimeOffset now,
        CancellationToken cancellationToken) => InTransactionAsync(
            () => DecideCoreAsync(claimId, reserveId, "Cancelled", null, actorId, ReserveAuthorityRoles.Handler,
                now, cancellationToken), cancellationToken);

    public Task<ReserveOverrideResult> SetOverrideAsync(
        Guid claimId,
        string reason,
        Guid actorId,
        string actorRole,
        CancellationToken cancellationToken) => InTransactionAsync(
            () => SetOverrideCoreAsync(claimId, reason, actorId, actorRole, cancellationToken), cancellationToken);

    public async Task<ReserveListDto?> ListAsync(Guid claimId, CancellationToken cancellationToken)
    {
        var claim = await dbContext.Claims.AsNoTracking().SingleOrDefaultAsync(
            value => value.Id == claimId, cancellationToken);
        if (claim is null)
        {
            return null;
        }

        var components = await dbContext.ClaimReserveComponents.AsNoTracking()
            .Where(value => value.ClaimId == claimId)
            .OrderBy(value => value.ComponentType)
            .ToListAsync(cancellationToken);
        var history = await dbContext.ReserveHistoryEntries.AsNoTracking()
            .Where(value => value.ClaimId == claimId)
            .OrderBy(value => value.ChangeSequence)
            .ToListAsync(cancellationToken);
        var latestEvents = ReserveTransactionLedger.GetLatestEvents(history);
        var firstEvents = history.GroupBy(value => value.ReserveTransactionId)
            .ToDictionary(group => group.Key, group => group.MinBy(value => value.ChangeSequence)!);
        var approvedEventIds = latestEvents
            .Where(value => value.Status == "Approved")
            .Select(value => value.Id)
            .ToArray();
        var postings = await dbContext.ReservePostingProjections.AsNoTracking()
            .Where(value => approvedEventIds.Contains(value.ReserveHistoryId))
            .ToDictionaryAsync(value => value.ReserveHistoryId, cancellationToken);
        var componentLookup = components.ToDictionary(value => value.Id);

        var componentBalances = components.Select(component =>
        {
            var componentEvents = latestEvents.Where(value => value.ReserveComponentId == component.Id).ToArray();
            return new ReserveComponentBalanceDto(
                component.ComponentType,
                ReserveTransactionLedger.GetApprovedBalance(componentEvents),
                ReserveTransactionLedger.GetPendingAmount(componentEvents));
        }).ToArray();

        var transactions = latestEvents
            .OrderByDescending(value => firstEvents[value.ReserveTransactionId].CreatedAt)
            .ThenByDescending(value => value.ReserveTransactionId)
            .Select(value =>
            {
                var first = firstEvents[value.ReserveTransactionId];
                var component = componentLookup[value.ReserveComponentId];
                var posting = postings.GetValueOrDefault(value.Id);
                return new ReserveTransactionDto(
                    value.ReserveTransactionId,
                    value.ReserveComponentId,
                    component.ComponentType,
                    value.Amount,
                    value.Status,
                    first.ChangeReason,
                    first.ChangedBy,
                    first.CreatedAt,
                    value.ApprovedBy,
                    value.ApprovedAt,
                    value.RejectionReason,
                    posting?.PostingStatus ?? value.PostingStatus,
                    posting?.PostingJobId);
            }).ToArray();

        return new ReserveListDto(
            claim.Id,
            componentBalances.Sum(value => value.CurrentBalance),
            claim.ReserveOverrideEnabled,
            claim.ReserveOverrideReason,
            componentBalances,
            transactions);
    }

    public async Task<PagedResult<ReserveHistoryItemDto>?> GetHistoryAsync(
        Guid claimId, int page, int pageSize, CancellationToken cancellationToken)
    {
        if (!await dbContext.Claims.AnyAsync(value => value.Id == claimId, cancellationToken))
        {
            return null;
        }

        var query = dbContext.ReserveHistoryEntries.AsNoTracking()
            .Where(value => value.ClaimId == claimId);
        var totalCount = await query.CountAsync(cancellationToken);
        var skip = ((long)page - 1) * pageSize;
        if (skip > int.MaxValue)
        {
            return new PagedResult<ReserveHistoryItemDto>([], page, pageSize, totalCount);
        }
        var entries = await query
            .OrderByDescending(value => value.CreatedAt)
            .ThenByDescending(value => value.ChangeSequence)
            .ThenByDescending(value => value.Id)
            .Skip((int)skip)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        if (entries.Count == 0)
        {
            return new PagedResult<ReserveHistoryItemDto>([], page, pageSize, totalCount);
        }

        var componentIds = entries.Select(value => value.ReserveComponentId).Distinct().ToArray();
        var components = await dbContext.ClaimReserveComponents.AsNoTracking()
            .Where(value => componentIds.Contains(value.Id))
            .ToDictionaryAsync(value => value.Id, cancellationToken);
        var entryIds = entries.Select(value => value.Id).ToArray();
        var postings = await dbContext.ReservePostingProjections.AsNoTracking()
            .Where(value => entryIds.Contains(value.ReserveHistoryId))
            .ToDictionaryAsync(value => value.ReserveHistoryId, cancellationToken);

        var items = entries.Select(entry =>
        {
            var posting = postings.GetValueOrDefault(entry.Id);
            return new ReserveHistoryItemDto(
                entry.Id,
                entry.ReserveTransactionId,
                entry.ReserveComponentId,
                components[entry.ReserveComponentId].ComponentType,
                entry.ChangeSequence,
                entry.Amount,
                entry.PreviousAmount,
                entry.NewAmount,
                entry.Status,
                entry.ChangeReason,
                entry.ChangedBy,
                entry.CreatedAt,
                entry.ApprovedBy,
                entry.ApprovedAt,
                entry.RejectionReason,
                posting?.PostingStatus ?? entry.PostingStatus,
                posting?.PostingJobId);
        }).ToArray();
        return new PagedResult<ReserveHistoryItemDto>(items, page, pageSize, totalCount);
    }

    private async Task<ReserveCommandResult> CreateCoreAsync(
        CreateReserveCommand command,
        Guid actorId,
        string actorRole,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var claim = await GetClaimAsync(command.ClaimId, cancellationToken);
        if (!claim.PolicyId.HasValue)
        {
            throw Failure("policyId", "A policy must be linked before creating reserves.", "POLICY_REQUIRED");
        }

        var evaluation = ReserveTransactionPolicy.Evaluate(command.ComponentType, command.Amount);
        if (!evaluation.IsValid)
        {
            throw Failure("amount", TransactionErrorMessage(evaluation.ErrorCode!), evaluation.ErrorCode!);
        }

        EnsureCanSubmit(evaluation.RequiredRole, actorRole);
        var componentType = ReserveComponents.Normalize(command.ComponentType);
        var component = await dbContext.ClaimReserveComponents.SingleOrDefaultAsync(value =>
            value.ClaimId == claim.Id && value.ComponentType == componentType, cancellationToken);
        if (component is null)
        {
            component = new ClaimReserveComponent
            {
                Id = Guid.NewGuid(), ClaimId = claim.Id, ComponentType = componentType, CurrentAmount = 0m
            };
            dbContext.ClaimReserveComponents.Add(component);
        }

        var allHistory = await dbContext.ReserveHistoryEntries.AsNoTracking()
            .Where(value => value.ClaimId == claim.Id)
            .ToListAsync(cancellationToken);
        var latestEvents = ReserveTransactionLedger.GetLatestEvents(allHistory);
        var currentAggregate = ReserveTransactionLedger.GetApprovedBalance(latestEvents);
        var aggregate = ReserveAggregatePolicy.Evaluate(
            currentAggregate,
            command.Amount,
            claim.ReserveOverrideEnabled,
            claim.ReserveOverrideEnabled ? ReserveAuthorityRoles.Manager : null,
            claim.ReserveOverrideReason);
        EnsureAggregateAllowed(aggregate);

        var componentBalance = ReserveTransactionLedger.GetApprovedBalance(
            latestEvents.Where(value => value.ReserveComponentId == component.Id));
        component.CurrentAmount = componentBalance + (evaluation.AutoApproved ? command.Amount : 0m);
        var transactionId = Guid.NewGuid();
        var sequence = await GetNextSequenceAsync(component.Id, cancellationToken);
        var eventId = Guid.NewGuid();
        var status = evaluation.AutoApproved ? "Approved" : "PendingApproval";
        var eventRecord = CreateHistoryEvent(
            eventId, transactionId, claim.Id, component.Id, sequence, command.Amount,
            componentBalance, component.CurrentAmount, status, command.Reason, actorId, now,
            evaluation.AutoApproved ? actorId : null, evaluation.AutoApproved ? now : null);
        dbContext.ReserveHistoryEntries.Add(eventRecord);
        if (evaluation.AutoApproved)
        {
            AddPostingProjection(eventRecord);
        }

        MarkClaimModified(claim, actorId);
        await auditLogService.AddAsync(new ClaimAuditEvent(
            claim.Id, "RESERVE_CREATED", "Reserve transaction submitted.", actorId, transactionId,
            NewValues: SerializeReserve(eventRecord)), cancellationToken);
        if (evaluation.AutoApproved)
        {
            await auditLogService.AddAsync(new ClaimAuditEvent(
                claim.Id, "RESERVE_AUTO_APPROVED", "Reserve transaction was auto-approved.", actorId, transactionId,
                NewValues: SerializeReserve(eventRecord)), cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new ReserveCommandResult(
            transactionId, claim.Id, component.Id, component.ComponentType, command.Amount, status,
            component.CurrentAmount, aggregate.ProjectedTotal, aggregate.LimitExceeded,
            evaluation.AutoApproved ? "Pending" : "NotScheduled");
    }

    private async Task<ReserveCommandResult> DecideCoreAsync(
        Guid claimId,
        Guid reserveId,
        string newStatus,
        string? reason,
        Guid actorId,
        string actorRole,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var claim = await GetClaimAsync(claimId, cancellationToken);
        var events = await dbContext.ReserveHistoryEntries.Where(value =>
                value.ClaimId == claim.Id && value.ReserveTransactionId == reserveId)
            .OrderBy(value => value.ChangeSequence)
            .ToListAsync(cancellationToken);
        if (events.Count == 0)
        {
            throw new KeyNotFoundException();
        }

        var current = events[^1];
        if (current.Status != "PendingApproval")
        {
            throw Failure("reserveId", "Only a PendingApproval reserve can be decided or retracted.", "RESERVE_NOT_PENDING");
        }

        var component = await dbContext.ClaimReserveComponents.SingleOrDefaultAsync(value =>
            value.Id == current.ReserveComponentId && value.ClaimId == claim.Id, cancellationToken)
            ?? throw new KeyNotFoundException();
        var submission = events[0];
        if (newStatus == "Cancelled")
        {
            if (submission.ChangedBy != actorId)
            {
                throw new UnauthorizedAccessException("Only the reserve submitter may retract a pending reserve.");
            }
        }
        else
        {
            var authority = ReserveTransactionPolicy.Evaluate(component.ComponentType, current.Amount);
            if (newStatus == "Approved")
            {
                var approval = ReserveApprovalPolicy.Evaluate(
                    submission.ChangedBy, actorId, actorRole, component.ComponentType, current.Amount);
                if (!approval.IsAllowed)
                {
                    if (approval.Blocker == ReserveApprovalBlockers.InsufficientAuthority)
                    {
                        throw new UnauthorizedAccessException("The current role lacks authority for this reserve transaction.");
                    }

                    var message = approval.Blocker == ReserveApprovalBlockers.SelfApproval
                        ? "Self-approval is not permitted."
                        : approval.Blocker ?? "The reserve transaction cannot be approved.";
                    throw Failure("reserveId", message, approval.Blocker ?? "RESERVE_DECISION_NOT_ALLOWED");
                }
            }
            else if (!HasDecisionAuthority(authority.RequiredRole, actorRole))
            {
                throw new UnauthorizedAccessException("The current role lacks authority for this reserve transaction.");
            }
        }

        var allHistory = await dbContext.ReserveHistoryEntries.AsNoTracking()
            .Where(value => value.ClaimId == claim.Id)
            .ToListAsync(cancellationToken);
        var latestEvents = ReserveTransactionLedger.GetLatestEvents(allHistory);
        var currentAggregate = ReserveTransactionLedger.GetApprovedBalance(latestEvents);
        var aggregate = new ReserveAggregateEvaluation(false, true, currentAggregate + current.Amount);
        if (newStatus == "Approved")
        {
            aggregate = ReserveAggregatePolicy.Evaluate(
                currentAggregate,
                current.Amount,
                claim.ReserveOverrideEnabled,
                claim.ReserveOverrideEnabled ? ReserveAuthorityRoles.Manager : null,
                claim.ReserveOverrideReason);
            EnsureAggregateAllowed(aggregate);
        }

        var balance = ReserveTransactionLedger.GetApprovedBalance(
            latestEvents.Where(value => value.ReserveComponentId == component.Id));
        var nextBalance = newStatus == "Approved" ? balance + current.Amount : balance;
        component.CurrentAmount = nextBalance;
        var eventRecord = CreateHistoryEvent(
            Guid.NewGuid(), reserveId, claim.Id, component.Id,
            await GetNextSequenceAsync(component.Id, cancellationToken), current.Amount,
            balance, nextBalance, newStatus, current.ChangeReason, actorId, now,
            newStatus == "Approved" ? actorId : null, newStatus == "Approved" ? now : null,
            newStatus == "Rejected" ? reason : null);
        if (newStatus == "Approved")
        {
            AddPostingProjection(eventRecord);
        }

        dbContext.ReserveHistoryEntries.Add(eventRecord);
        MarkClaimModified(claim, actorId);
        var eventType = newStatus switch
        {
            "Approved" => "RESERVE_APPROVED",
            "Rejected" => "RESERVE_REJECTED",
            _ => "RESERVE_RETRACTED"
        };
        await auditLogService.AddAsync(new ClaimAuditEvent(
            claim.Id, eventType, $"Reserve transaction {newStatus.ToLowerInvariant()}.", actorId, reserveId,
            OldValues: SerializeReserve(current),
            NewValues: JsonSerializer.Serialize(new
            {
                reserveTransactionId = reserveId,
                status = newStatus,
                amount = current.Amount,
                previousAmount = balance,
                newAmount = nextBalance,
                reason
            })), cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new ReserveCommandResult(
            reserveId, claim.Id, component.Id, component.ComponentType, current.Amount, newStatus,
            component.CurrentAmount, aggregate.ProjectedTotal, aggregate.LimitExceeded,
            newStatus == "Approved" ? "Pending" : "NotScheduled");
    }

    private async Task<ReserveOverrideResult> SetOverrideCoreAsync(
        Guid claimId, string reason, Guid actorId, string actorRole, CancellationToken cancellationToken)
    {
        if (!string.Equals(actorRole, ReserveAuthorityRoles.Manager, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("Only a manager may set a reserve override.");
        }

        var claim = await GetClaimAsync(claimId, cancellationToken);
        if (claim.ReserveOverrideEnabled && claim.ReserveOverrideReason == reason)
        {
            return new ReserveOverrideResult(claim.Id, true, reason);
        }

        var oldReason = claim.ReserveOverrideReason;
        claim.ReserveOverrideEnabled = true;
        claim.ReserveOverrideReason = reason;
        MarkClaimModified(claim, actorId);
        await auditLogService.AddAsync(new ClaimAuditEvent(
            claim.Id, "RESERVE_OVERRIDE_SET", "Manager reserve override set.", actorId,
            OldValues: JsonSerializer.Serialize(new { enabled = oldReason is not null, reason = oldReason }),
            NewValues: JsonSerializer.Serialize(new { enabled = true, reason })), cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new ReserveOverrideResult(claim.Id, true, reason);
    }

    private async Task<Claim> GetClaimAsync(Guid claimId, CancellationToken cancellationToken) =>
        await dbContext.Claims.SingleOrDefaultAsync(value => value.Id == claimId, cancellationToken)
        ?? throw new KeyNotFoundException();

    private async Task<int> GetNextSequenceAsync(Guid componentId, CancellationToken cancellationToken)
    {
        var maxSequence = await dbContext.ReserveHistoryEntries
            .Where(value => value.ReserveComponentId == componentId)
            .Select(value => (int?)value.ChangeSequence)
            .MaxAsync(cancellationToken);
        return (maxSequence ?? 0) + 1;
    }

    private static ReserveHistory CreateHistoryEvent(
        Guid eventId,
        Guid transactionId,
        Guid claimId,
        Guid componentId,
        int sequence,
        decimal amount,
        decimal previousAmount,
        decimal newAmount,
        string status,
        string reason,
        Guid actorId,
        DateTimeOffset now,
        Guid? approvedBy,
        DateTimeOffset? approvedAt,
        string? rejectionReason = null) => new()
    {
        Id = eventId,
        ReserveTransactionId = transactionId,
        ClaimId = claimId,
        ReserveComponentId = componentId,
        ChangeSequence = sequence,
        Amount = amount,
        PreviousAmount = previousAmount,
        NewAmount = newAmount,
        ChangeReason = reason,
        ChangedBy = actorId,
        Status = status,
        ApprovedBy = approvedBy,
        ApprovedAt = approvedAt,
        RejectionReason = rejectionReason,
        PostingStatus = status == "Approved" ? "Pending" : "NotScheduled",
        IdempotencyKey = $"Reserve:{transactionId}:Change:{sequence}",
        CreatedAt = now
    };

    private void AddPostingProjection(ReserveHistory eventRecord)
    {
        dbContext.ReservePostingProjections.Add(new ReservePostingProjection
        {
            Id = Guid.NewGuid(),
            ReserveHistoryId = eventRecord.Id,
            PostingStatus = "Pending",
            PostedAmount = eventRecord.Amount
        });
        dbContext.ReservePostingOutboxItems.Add(CreateOutboxItem(eventRecord));
    }

    internal static ReservePostingOutboxItem CreateOutboxItem(ReserveHistory eventRecord) => new()
    {
        Id = Guid.NewGuid(),
        ReserveHistoryId = eventRecord.Id,
        ReserveTransactionId = eventRecord.ReserveTransactionId,
        ClaimId = eventRecord.ClaimId,
        ChangeSequence = eventRecord.ChangeSequence,
        IdempotencyKey = eventRecord.IdempotencyKey
    };

    private static void EnsureCanSubmit(string requiredRole, string actorRole)
    {
        var allowed = requiredRole switch
        {
            ReserveAuthorityRoles.Handler => true,
            ReserveAuthorityRoles.Supervisor => actorRole is ReserveAuthorityRoles.Supervisor or ReserveAuthorityRoles.Manager,
            ReserveAuthorityRoles.Manager => actorRole == ReserveAuthorityRoles.Manager,
            _ => false
        };
        if (!allowed)
        {
            throw new UnauthorizedAccessException("The current role lacks authority for this reserve transaction.");
        }
    }

    private static bool HasDecisionAuthority(string requiredRole, string actorRole) => requiredRole switch
    {
        ReserveAuthorityRoles.Supervisor => actorRole is ReserveAuthorityRoles.Supervisor or ReserveAuthorityRoles.Manager,
        ReserveAuthorityRoles.Manager => actorRole == ReserveAuthorityRoles.Manager,
        _ => false
    };

    private static void EnsureAggregateAllowed(ReserveAggregateEvaluation aggregate)
    {
        if (aggregate.IsAllowed)
        {
            return;
        }

        throw new ReserveWorkflowValidationException(
            [new ValidationFailure("amount", "A manager reserve override is required to exceed the aggregate reserve limit.")],
            [ReserveAggregateBlockers.ManagerOverrideRequired],
            ["The projected approved reserve total exceeds $10,000,000."]);
    }

    private static ReserveWorkflowValidationException Failure(string field, string message, string blocker) =>
        new([new ValidationFailure(field, message)], [blocker]);

    private static string TransactionErrorMessage(string errorCode) => errorCode switch
    {
        ReserveTransactionErrors.InvalidComponent => "Reserve component is not supported.",
        ReserveTransactionErrors.NegativeAmountNotAllowed => "Only SubrogationRecoverable reserves may be negative.",
        ReserveTransactionErrors.AmountPrecision => "Reserve amount may have no more than four decimal places.",
        ReserveTransactionErrors.AmountOutOfRange => "Reserve amount is outside the supported monetary range.",
        _ => "Reserve transaction is invalid."
    };

    private void MarkClaimModified(Claim claim, Guid actorId)
    {
        claim.UserModified = actorId;
        dbContext.Entry(claim).Property(value => value.UserModified).IsModified = true;
    }

    private static string SerializeReserve(ReserveHistory entry) => JsonSerializer.Serialize(new
    {
        reserveTransactionId = entry.ReserveTransactionId,
        entry.ReserveComponentId,
        entry.ChangeSequence,
        entry.Amount,
        entry.PreviousAmount,
        entry.NewAmount,
        entry.Status
    });

    private async Task<T> InTransactionAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken)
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
