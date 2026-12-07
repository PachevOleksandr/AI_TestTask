using System.Data;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence;

public sealed class EfClaimPartyStore(ClaimsDbContext dbContext, IAuditLogService auditLogService) : IClaimPartyStore
{
    public Task<ClaimPartyDto> AddAsync(
        Guid claimId, CreateClaimParty input, Guid actorId, CancellationToken cancellationToken) =>
        ExecuteInTransactionAsync(() => AddCoreAsync(claimId, input, actorId, cancellationToken), cancellationToken);

    public async Task RemoveAsync(Guid claimId, Guid partyId, Guid actorId, CancellationToken cancellationToken) =>
        _ = await ExecuteInTransactionAsync(async () =>
        {
            await RemoveCoreAsync(claimId, partyId, actorId, cancellationToken);
            return true;
        }, cancellationToken);

    private async Task<ClaimPartyDto> AddCoreAsync(
        Guid claimId, CreateClaimParty input, Guid actorId, CancellationToken cancellationToken)
    {
        var claimExists = await dbContext.Claims.AnyAsync(claim => claim.Id == claimId, cancellationToken);
        if (!claimExists)
        {
            throw new KeyNotFoundException();
        }

        var party = new ClaimParty
        {
            Id = Guid.NewGuid(),
            ClaimId = claimId,
            Role = input.Role,
            PartyType = input.PartyType,
            FirstName = input.FirstName ?? string.Empty,
            LastName = input.LastName ?? string.Empty,
            CompanyName = input.CompanyName,
            Email = input.Email,
            Phone = input.Phone
        };
        dbContext.ClaimParties.Add(party);
        await auditLogService.AddAsync(new ClaimAuditEvent(
            claimId, "PARTY_ADDED", "Party added to claim.", actorId, party.Id,
            NewValues: System.Text.Json.JsonSerializer.Serialize(new { party.Role, party.PartyType })), cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new ClaimPartyDto(party.Id, party.Role, party.PartyType, party.FirstName, party.LastName,
            party.CompanyName, party.Email, party.Phone);
    }

    private async Task RemoveCoreAsync(
        Guid claimId, Guid partyId, Guid actorId, CancellationToken cancellationToken)
    {
        var party = await dbContext.ClaimParties.SingleOrDefaultAsync(
            value => value.Id == partyId && value.ClaimId == claimId, cancellationToken)
            ?? throw new KeyNotFoundException();
        if (string.Equals(party.Role, "Claimant", StringComparison.OrdinalIgnoreCase))
        {
            var claimantCount = await dbContext.ClaimParties.CountAsync(value =>
                value.ClaimId == claimId && value.Role.ToUpper() == "CLAIMANT", cancellationToken);
            if (!ClaimPartyPolicy.CanRemoveParty(party.Role, claimantCount))
            {
                throw new FluentValidation.ValidationException(
                    [new FluentValidation.Results.ValidationFailure("partyId", "The final claimant cannot be removed.")]);
            }
        }

        dbContext.ClaimParties.Remove(party);
        await auditLogService.AddAsync(new ClaimAuditEvent(
            claimId, "PARTY_REMOVED", "Party removed from claim.", actorId, party.Id,
            OldValues: System.Text.Json.JsonSerializer.Serialize(new { party.Role, party.PartyType })), cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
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
