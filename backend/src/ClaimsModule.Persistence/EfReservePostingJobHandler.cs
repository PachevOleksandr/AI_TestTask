using System.Data;
using System.Globalization;
using System.Text.Json;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence;

public sealed class EfReservePostingJobHandler(
    ClaimsDbContext dbContext,
    IAuditLogService auditLogService,
    TimeProvider timeProvider,
    IBackgroundOrganisationContext organisationContext)
    : IReservePostingJobHandler, IReservePostingFailureHandler
{
    private const string DebitAccount = "Change in Outstanding Reserves";
    private const string CreditAccount = "Outstanding Loss Reserves";

    public Task HandleAsync(
        Guid organisationId,
        Guid reserveId,
        Guid reserveHistoryId,
        Guid claimId,
        string idempotencyKey,
        string hangfireJobId,
        CancellationToken cancellationToken)
    {
        organisationContext.SetOrganisationId(organisationId);
        return InTransactionAsync(async () =>
        {
            var history = await GetApprovedHistoryAsync(
                reserveId, reserveHistoryId, claimId, idempotencyKey, cancellationToken);
            var projection = await GetProjectionAsync(reserveHistoryId, cancellationToken);
            if (projection.PostingStatus == "Posted")
            {
                return;
            }

            var now = timeProvider.GetUtcNow();
            projection.PostingStatus = "Posted";
            projection.PostingJobId = hangfireJobId;
            projection.DebitAccount = DebitAccount;
            projection.CreditAccount = CreditAccount;
            projection.PostedAmount = history.Amount;
            projection.FailureDetails = null;
            projection.CompletedAt = now;
            await auditLogService.AddAsync(new ClaimAuditEvent(
                claimId,
                "GL_POSTING_SIMULATED",
                $"GL posting simulated: DR {DebitAccount} / CR {CreditAccount}, amount {FormatAmount(history.Amount)}.",
                RelatedEntityId: reserveId,
                NewValues: JsonSerializer.Serialize(new
                {
                    reserveId,
                    reserveHistoryId,
                    history.Amount,
                    debitAccount = DebitAccount,
                    creditAccount = CreditAccount,
                    postingJobId = hangfireJobId,
                    idempotencyKey
                })), cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }

    public Task MarkFinalFailureAsync(
        Guid organisationId,
        Guid reserveId,
        Guid reserveHistoryId,
        Guid claimId,
        string idempotencyKey,
        string hangfireJobId,
        string failureDetails,
        CancellationToken cancellationToken)
    {
        organisationContext.SetOrganisationId(organisationId);
        return InTransactionAsync(async () =>
        {
            _ = await GetApprovedHistoryAsync(
                reserveId, reserveHistoryId, claimId, idempotencyKey, cancellationToken);
            var projection = await GetProjectionAsync(reserveHistoryId, cancellationToken);
            if (projection.PostingStatus is "Posted" or "Failed")
            {
                return;
            }

            var now = timeProvider.GetUtcNow();
            projection.PostingStatus = "Failed";
            projection.PostingJobId = hangfireJobId;
            projection.FailureDetails = failureDetails.Length <= 4000 ? failureDetails : failureDetails[..4000];
            projection.CompletedAt = now;
            await auditLogService.AddAsync(new ClaimAuditEvent(
                claimId,
                "GL_POSTING_FAILED",
                $"GL posting failed after Hangfire retries: {projection.FailureDetails}",
                RelatedEntityId: reserveId,
                NewValues: JsonSerializer.Serialize(new
                {
                    reserveId,
                    reserveHistoryId,
                    postingJobId = hangfireJobId,
                    idempotencyKey,
                    failureDetails = projection.FailureDetails
                })), cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }

    private async Task<ReserveHistory> GetApprovedHistoryAsync(
        Guid reserveId, Guid reserveHistoryId, Guid claimId, string idempotencyKey,
        CancellationToken cancellationToken) =>
        await dbContext.ReserveHistoryEntries.SingleOrDefaultAsync(history =>
                history.Id == reserveHistoryId && history.ReserveTransactionId == reserveId &&
                history.ClaimId == claimId && history.IdempotencyKey == idempotencyKey && history.Status == "Approved",
                cancellationToken)
        ?? throw new InvalidOperationException("The reserve posting job does not match an approved reserve event.");

    private async Task<ReservePostingProjection> GetProjectionAsync(
        Guid reserveHistoryId, CancellationToken cancellationToken) =>
        await dbContext.ReservePostingProjections.SingleOrDefaultAsync(
            projection => projection.ReserveHistoryId == reserveHistoryId, cancellationToken)
        ?? throw new InvalidOperationException("The reserve posting projection was not found.");

    private static string FormatAmount(decimal amount) =>
        amount.ToString("#,##0.####", CultureInfo.InvariantCulture);

    private async Task InTransactionAsync(Func<Task> operation, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is not null || !dbContext.Database.IsRelational())
        {
            await operation();
            return;
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        try
        {
            await strategy.ExecuteAsync(async () =>
            {
                dbContext.ChangeTracker.Clear();
                await using var transaction = await dbContext.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable, cancellationToken);
                await operation();
                await transaction.CommitAsync(cancellationToken);
            });
        }
        catch
        {
            dbContext.ChangeTracker.Clear();
            throw;
        }
    }
}
