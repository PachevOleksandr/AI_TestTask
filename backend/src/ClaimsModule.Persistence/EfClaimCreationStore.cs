using System.Data;
using System.Data.Common;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ClaimsModule.Persistence;

public sealed class EfClaimCreationStore(
    ClaimsDbContext dbContext,
    IOrganisationContext organisationContext,
    IAuditLogService auditLogService) : IClaimCreationStore
{
    public Task CreateAsync(
        Claim claim,
        int claimYear,
        IReadOnlyList<ClaimAuditEvent> auditEvents,
        CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is not null)
        {
            return CreateCoreAsync(claim, claimYear, auditEvents, cancellationToken);
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async () =>
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            await CreateCoreAsync(claim, claimYear, auditEvents, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    private async Task CreateCoreAsync(
        Claim claim,
        int claimYear,
        IReadOnlyList<ClaimAuditEvent> auditEvents,
        CancellationToken cancellationToken)
    {
        var sequence = await AllocateSequenceAsync(claimYear, cancellationToken);
        claim.ClaimNumber = $"CLM-{claimYear}-{sequence:D7}";
        dbContext.Claims.Add(claim);
        foreach (var history in claim.ReserveComponents.SelectMany(component => component.History)
                     .Where(history => history.Status == "Approved"))
        {
            dbContext.ReservePostingProjections.Add(new ReservePostingProjection
            {
                Id = Guid.NewGuid(),
                ReserveHistoryId = history.Id,
                PostingStatus = "Pending",
                PostedAmount = history.Amount
            });
            dbContext.ReservePostingOutboxItems.Add(EfReserveStore.CreateOutboxItem(history));
        }

        foreach (var auditEvent in auditEvents)
        {
            await auditLogService.AddAsync(auditEvent, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<long> AllocateSequenceAsync(int claimYear, CancellationToken cancellationToken)
    {
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = """
            MERGE dbo.ClaimNumberCounters WITH (HOLDLOCK) AS target
            USING (SELECT @organisationId AS OrganisationId, @claimYear AS ClaimYear) AS source
            ON target.OrganisationId = source.OrganisationId AND target.ClaimYear = source.ClaimYear
            WHEN MATCHED THEN UPDATE SET LastSequence = target.LastSequence + 1, UpdatedAt = SYSUTCDATETIME()
            WHEN NOT MATCHED THEN INSERT (Id, OrganisationId, CreatedAt, ClaimYear, LastSequence)
                VALUES (NEWID(), source.OrganisationId, SYSUTCDATETIME(), source.ClaimYear, 1)
            OUTPUT inserted.LastSequence;
            """;
        AddParameter(command, "@organisationId", organisationContext.OrganisationId);
        AddParameter(command, "@claimYear", claimYear);
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
