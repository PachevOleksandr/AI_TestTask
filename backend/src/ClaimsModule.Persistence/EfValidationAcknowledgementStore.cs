using System.Data;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Claims;
using FluentValidation;
using FluentValidation.Results;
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

    public Task<RecheckValidationIssueResult> RecheckIssueAsync(
        Guid claimId,
        Guid issueId,
        Guid userId,
        DateTimeOffset checkedAt,
        CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is not null || !dbContext.Database.IsRelational())
        {
            return RecheckCoreAsync(claimId, issueId, userId, checkedAt, cancellationToken);
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var result = await RecheckCoreAsync(claimId, issueId, userId, checkedAt, cancellationToken);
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

    private async Task<RecheckValidationIssueResult> RecheckCoreAsync(
        Guid claimId,
        Guid issueId,
        Guid userId,
        DateTimeOffset checkedAt,
        CancellationToken cancellationToken)
    {
        var issue = await dbContext.ClaimValidationIssues.SingleOrDefaultAsync(
            value => value.Id == issueId && value.ClaimId == claimId, cancellationToken)
            ?? throw new KeyNotFoundException();
        if (!FnolIssueCodes.IsSupported(issue.Code))
        {
            throw new ValidationException([new ValidationFailure("issueId", "This validation issue cannot be rechecked.")]);
        }

        var claim = await dbContext.Claims
            .Include(value => value.LossEvent)
            .Include(value => value.Policy)
            .SingleOrDefaultAsync(value => value.Id == claimId, cancellationToken)
            ?? throw new KeyNotFoundException();
        var lossEvent = claim.LossEvent ?? throw new InvalidOperationException("Claim loss details are missing.");
        var causeCodeIsActive = await dbContext.CauseOfLossCodes.AnyAsync(
            value => value.Code == lossEvent.CauseOfLossCode && value.IsActive, cancellationToken);
        var riskObjectCount = await dbContext.ClaimRiskObjects.CountAsync(
            value => value.ClaimId == claimId, cancellationToken);
        var hasClaimant = await dbContext.ClaimParties.AnyAsync(
            value => value.ClaimId == claimId && value.Role.ToUpper() == "CLAIMANT", cancellationToken);
        var currentIssues = FnolValidationPolicy.Validate(new FnolValidationRequest
        {
            LossDate = lossEvent.LossDate,
            Today = DateOnly.FromDateTime(checkedAt.UtcDateTime),
            CauseCodeIsActive = causeCodeIsActive,
            LossDescription = lossEvent.Description,
            HasPolicy = claim.Policy is not null,
            PolicyEffectiveDate = claim.Policy?.EffectiveDate,
            PolicyExpirationDate = claim.Policy?.ExpirationDate,
            RiskObjectCount = riskObjectCount,
            HasClaimant = hasClaimant
        });
        var stillApplies = currentIssues.Any(value => value.Code == issue.Code);
        if (stillApplies)
        {
            return new RecheckValidationIssueResult(issue.Id, Deleted: false);
        }

        var previousAcknowledgedBy = issue.AcknowledgedBy;
        var previousAcknowledgedAt = issue.AcknowledgedAt;
        dbContext.ClaimValidationIssues.Remove(issue);
        await auditLogService.AddAsync(new ClaimAuditEvent(
            claimId,
            "VALIDATION_ISSUE_DELETED",
            $"Validation issue {issue.Code} no longer applies after recheck and was deleted.",
            userId,
            issueId,
            OldValues: System.Text.Json.JsonSerializer.Serialize(new
            {
                issue.Code,
                issue.Severity,
                issue.Message,
                acknowledgedBy = previousAcknowledgedBy,
                acknowledgedAt = previousAcknowledgedAt
            }),
            NewValues: System.Text.Json.JsonSerializer.Serialize(new
            {
                deleted = true
            })), cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new RecheckValidationIssueResult(issueId, Deleted: true);
    }

    private static ClaimValidationIssueDto ToDto(ClaimValidationIssue issue) =>
        new(issue.Id, issue.Code, issue.Severity, issue.Message, issue.AcknowledgedBy, issue.AcknowledgedAt);
}
