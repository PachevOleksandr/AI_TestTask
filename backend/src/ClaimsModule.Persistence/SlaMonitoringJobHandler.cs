using System.Data;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence;

public sealed class SlaMonitoringJobHandler(
    ClaimsDbContext dbContext,
    IAuditLogService auditLogService,
    TimeProvider timeProvider,
    IBackgroundOrganisationContext organisationContext) : ISlaMonitoringJobHandler
{
    private static readonly TimeSpan StaleAfter = TimeSpan.FromHours(48);
    private static readonly TimeSpan DeduplicationWindow = TimeSpan.FromHours(24);

    public async Task ScanAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var staleBefore = now - StaleAfter;
        var staleClaims = await dbContext.Claims.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(claim => !claim.IsDeleted && (claim.Status == "Draft" || claim.Status == "Open") &&
                (claim.UpdatedAt ?? claim.CreatedAt) <= staleBefore)
            .Select(claim => new { claim.Id, claim.OrganisationId })
            .ToListAsync(cancellationToken);

        try
        {
            foreach (var claim in staleClaims)
            {
                cancellationToken.ThrowIfCancellationRequested();
                organisationContext.SetOrganisationId(claim.OrganisationId);
                await ProcessClaimAsync(claim.Id, now, cancellationToken);
            }
        }
        finally
        {
            organisationContext.Clear();
        }
    }

    private Task ProcessClaimAsync(Guid claimId, DateTimeOffset now, CancellationToken cancellationToken) =>
        InTransactionAsync(async () =>
        {
            var claim = await dbContext.Claims.SingleOrDefaultAsync(value => value.Id == claimId,
                cancellationToken);
            if (claim is null || (claim.Status != "Draft" && claim.Status != "Open") ||
                (claim.UpdatedAt ?? claim.CreatedAt) > now - StaleAfter)
            {
                return;
            }

            var breachState = await dbContext.ClaimSlaBreachStates.SingleOrDefaultAsync(
                value => value.ClaimId == claim.Id, cancellationToken);
            if (breachState is not null && breachState.LastBreachAt > now - DeduplicationWindow)
            {
                return;
            }

            if (breachState is null)
            {
                dbContext.ClaimSlaBreachStates.Add(new ClaimSlaBreachState
                {
                    Id = Guid.NewGuid(), ClaimId = claim.Id, LastBreachAt = now
                });
            }
            else
            {
                breachState.LastBreachAt = now;
            }

            await auditLogService.AddAsync(new ClaimAuditEvent(
                claim.Id,
                "SLA_BREACH_DETECTED",
                $"Claim has remained in {claim.Status} for at least 48 hours.",
                RelatedEntityId: claim.Id,
                NewValues: System.Text.Json.JsonSerializer.Serialize(new
                {
                    claim.Status,
                    staleAfterHours = (int)StaleAfter.TotalHours,
                    detectedAt = now
                })), cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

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
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            await operation();
            await transaction.CommitAsync(cancellationToken);
        });
    }
}
