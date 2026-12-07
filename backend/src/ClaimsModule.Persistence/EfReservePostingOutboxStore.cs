using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence;

public sealed class EfReservePostingOutboxStore(ClaimsDbContext dbContext) : IReservePostingOutboxStore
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

    private async Task<ReservePostingOutboxItem> GetOutboxItemAsync(
        Guid outboxId, CancellationToken cancellationToken) =>
        await dbContext.ReservePostingOutboxItems.IgnoreQueryFilters()
            .SingleOrDefaultAsync(item => item.Id == outboxId, cancellationToken)
        ?? throw new KeyNotFoundException($"Reserve posting outbox item '{outboxId}' was not found.");
}
