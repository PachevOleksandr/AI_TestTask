using System.Data;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence;

public sealed class EfValidationAcknowledgementStore(
    ClaimsDbContext dbContext,
    IAuditLogService auditLogService) : IValidationAcknowledgementStore
{
    public async Task<ClaimValidationIssueDto?> GetValidationIssueAsync(
        Guid claimId, Guid issueId, CancellationToken cancellationToken)
    {
        var issue = await dbContext.ClaimValidationIssues.AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == issueId && value.ClaimId == claimId, cancellationToken);
        return issue is null ? null : ToDto(issue);
    }

    public Task<ClaimValidationIssueDto> AcknowledgeWarningAsync(
        Guid claimId,
        Guid issueId,
        Guid userId,
        DateTimeOffset acknowledgedAt,
        CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is not null || !dbContext.Database.IsRelational())
        {
            return AcknowledgeCoreAsync(claimId, issueId, userId, acknowledgedAt, cancellationToken);
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var result = await AcknowledgeCoreAsync(claimId, issueId, userId, acknowledgedAt, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        });
    }

    private async Task<ClaimValidationIssueDto> AcknowledgeCoreAsync(
        Guid claimId,
        Guid issueId,
        Guid userId,
        DateTimeOffset acknowledgedAt,
        CancellationToken cancellationToken)
    {
        var issue = await dbContext.ClaimValidationIssues.SingleOrDefaultAsync(
            value => value.Id == issueId && value.ClaimId == claimId, cancellationToken)
            ?? throw new KeyNotFoundException();
        if (!issue.AcknowledgedAt.HasValue)
        {
            issue.AcknowledgedBy = userId;
            issue.AcknowledgedAt = acknowledgedAt;
            await auditLogService.AddAsync(new ClaimAuditEvent(
                claimId,
                "VALIDATION_WARNING_ACKNOWLEDGED",
                $"Validation warning {issue.Code} acknowledged.",
                userId,
                issueId,
                NewValues: System.Text.Json.JsonSerializer.Serialize(new
                {
                    issue.Code,
                    acknowledgedBy = userId,
                    acknowledgedAt
                })), cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return ToDto(issue);
    }

    private static ClaimValidationIssueDto ToDto(ClaimValidationIssue issue) =>
        new(issue.Id, issue.Code, issue.Severity, issue.Message, issue.IsResolved, issue.AcknowledgedBy, issue.AcknowledgedAt);
}
