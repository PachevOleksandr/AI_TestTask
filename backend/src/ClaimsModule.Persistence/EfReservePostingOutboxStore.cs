using ClaimsModule.Application.Abstractions;
using System.Data;
using System.Text.Json;
using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence;

public sealed class EfReservePostingOutboxStore(ClaimsDbContext dbContext, IAuditLogService auditLogService) : IReservePostingOutboxStore
{
    public async Task<IReadOnlyList<ReservePostingOutboxMessage>> GetReadyAsync(
        DateTimeOffset now, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        return await dbContext.ReservePostingOutboxItems.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(item => item.DispatchedAt == null && (item.NextAttemptAt == null || item.NextAttemptAt <= now))
            .OrderBy(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .Take(limit)
            .Select(item => new ReservePostingOutboxMessage(
                item.Id, item.OrganisationId, item.ReserveHistoryId, item.ReserveTransactionId, item.ClaimId,
                item.ChangeSequence, item.IdempotencyKey, item.DispatchAttempts))
            .ToListAsync(cancellationToken);
    }

    public async Task MarkEnqueuedAsync(
        Guid outboxId, string hangfireJobId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var item = await GetOutboxItemAsync(outboxId, cancellationToken);
        item.DispatchAttempts++;
        item.LastAttemptAt = now;
        item.DispatchedAt = now;
        item.HangfireJobId = hangfireJobId;
        item.LastError = null;
        item.NextAttemptAt = null;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkFailedAsync(
        Guid outboxId, string errorCode, DateTimeOffset nextAttemptAt, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var item = await GetOutboxItemAsync(outboxId, cancellationToken);
        item.DispatchAttempts++;
        item.LastAttemptAt = now;
        item.LastError = errorCode;
        item.NextAttemptAt = nextAttemptAt;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RetryFailedPostingAsync(
        Guid claimId, Guid reserveId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await InTransactionAsync(async () =>
        {
            var claimExists = await dbContext.Claims.AnyAsync(claim => claim.Id == claimId, cancellationToken);
            if (!claimExists) throw new KeyNotFoundException();
            var history = await dbContext.ReserveHistoryEntries
                .Where(entry => entry.ClaimId == claimId && entry.ReserveTransactionId == reserveId && entry.Status == "Approved")
                .OrderByDescending(entry => entry.ChangeSequence)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException();
            var projection = await dbContext.ReservePostingProjections.SingleOrDefaultAsync(
                item => item.ReserveHistoryId == history.Id, cancellationToken)
                ?? throw new KeyNotFoundException();
            if (projection.PostingStatus == "Pending") return;
            if (projection.PostingStatus != "Failed")
                throw new FluentValidation.ValidationException("Only a failed reserve posting can be retried.");
            var outbox = await dbContext.ReservePostingOutboxItems.SingleOrDefaultAsync(
                item => item.ReserveHistoryId == history.Id && item.ClaimId == claimId, cancellationToken)
                ?? throw new InvalidOperationException("The failed reserve posting has no outbox record.");
            var previousJobId = outbox.HangfireJobId;

            outbox.DispatchedAt = null;
            outbox.NextAttemptAt = now;
            outbox.LastError = null;
            outbox.HangfireJobId = null;
            outbox.LastAttemptAt = null;
            outbox.UpdatedAt = now;
            outbox.UserModified = actorId;
            projection.PostingStatus = "Pending";
            projection.UpdatedAt = now;
            projection.UserModified = actorId;
            projection.PostingJobId = null;
            projection.FailureDetails = null;
            projection.CompletedAt = null;
            await auditLogService.AddAsync(new ClaimAuditEvent(
                claimId,
                "GL_POSTING_RETRY_REQUESTED",
                "A failed GL posting was scheduled for retry.",
                actorId,
                reserveId,
                OldValues: JsonSerializer.Serialize(new { postingStatus = "Failed", postingJobId = previousJobId }),
                NewValues: JsonSerializer.Serialize(new { postingStatus = "Pending", history.IdempotencyKey })),
                cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }

    private async Task<ReservePostingOutboxItem> GetOutboxItemAsync(
        Guid outboxId, CancellationToken cancellationToken) =>
        await dbContext.ReservePostingOutboxItems.IgnoreQueryFilters()
            .SingleOrDefaultAsync(item => item.Id == outboxId, cancellationToken)
        ?? throw new KeyNotFoundException($"Reserve posting outbox item '{outboxId}' was not found.");

    private async Task InTransactionAsync(Func<Task> operation, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is not null || !dbContext.Database.IsRelational())
        {
            await operation();
            return;
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            await operation();
            await transaction.CommitAsync(cancellationToken);
        });
    }
}
