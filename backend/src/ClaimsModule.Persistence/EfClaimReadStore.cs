using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence;

public sealed class EfClaimReadStore(ClaimsDbContext dbContext) : IClaimReadStore
{
    private const int RecentAuditLimit = 10;

    public async Task<PagedResult<ClaimListItem>> ListClaimsAsync(
        ListClaimsQuery request, CancellationToken cancellationToken)
    {
        var claims = dbContext.Claims.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            claims = claims.Where(claim => claim.Status == request.Status);
        }

        if (request.DateFrom is { } dateFrom)
        {
            claims = claims.Where(claim => claim.LossEvent!.LossDate >= dateFrom);
        }

        if (request.DateTo is { } dateTo)
        {
            claims = claims.Where(claim => claim.LossEvent!.LossDate <= dateTo);
        }

        if (request.AssignedHandlerId is { } handlerId)
        {
            claims = claims.Where(claim => claim.AssignedHandlerId == handlerId);
        }

        if (!string.IsNullOrWhiteSpace(request.CauseOfLossCode))
        {
            var causeCode = request.CauseOfLossCode.Trim();
            claims = claims.Where(claim => claim.LossEvent!.CauseOfLossCode == causeCode);
        }

        if (request.PolicyId is { } policyId)
        {
            claims = claims.Where(claim => claim.PolicyId == policyId);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            claims = claims.Where(claim => claim.ClaimNumber.Contains(search) ||
                (claim.Policy != null && claim.Policy.ClientName.Contains(search)));
        }

        var totalCount = await claims.CountAsync(cancellationToken);
        var skip = ((long)request.Page - 1) * request.PageSize;
        if (skip > int.MaxValue)
        {
            return new PagedResult<ClaimListItem>([], request.Page, request.PageSize, totalCount);
        }

        var items = await claims
            .OrderByDescending(claim => claim.CreatedAt)
            .ThenByDescending(claim => claim.Id)
            .Skip((int)skip)
            .Take(request.PageSize)
            .Select(claim => new ClaimListItem(
                claim.Id,
                claim.ClaimNumber,
                claim.Policy == null ? null : claim.Policy.ClientName,
                claim.Policy == null ? null : claim.Policy.PolicyNumber,
                claim.LossEvent!.LossDate,
                claim.Status,
                claim.ReserveComponents.Sum(component => component.CurrentAmount)))
            .ToListAsync(cancellationToken);

        return new PagedResult<ClaimListItem>(items, request.Page, request.PageSize, totalCount);
    }

    public async Task<ClaimDetailDto?> GetClaimDetailAsync(Guid claimId, CancellationToken cancellationToken)
    {
        var claim = await dbContext.Claims.AsNoTracking()
            .AsSplitQuery()
            .Include(value => value.Policy)
            .Include(value => value.LossEvent)
            .Include(value => value.Parties)
            .Include(value => value.RiskObjects)
            .Include(value => value.ReserveComponents)
                .ThenInclude(component => component.History)
            .Include(value => value.Documents)
            .Include(value => value.ValidationIssues)
            .SingleOrDefaultAsync(value => value.Id == claimId, cancellationToken);
        if (claim is null)
        {
            return null;
        }

        var audit = await dbContext.ClaimAuditLogs.AsNoTracking()
            .Where(value => value.ClaimId == claimId)
            .OrderByDescending(value => value.CreatedAt)
            .ThenByDescending(value => value.Id)
            .Take(RecentAuditLimit)
            .Select(ToAuditDto())
            .ToListAsync(cancellationToken);

        var currentReserveEvents = ReserveTransactionLedger.GetLatestEvents(
            claim.ReserveComponents.SelectMany(component => component.History));
        var reserves = claim.ReserveComponents
            .OrderBy(component => component.ComponentType)
            .Select(component => new ClaimReserveSummaryDto(
                component.ComponentType,
                component.CurrentAmount,
                ReserveTransactionLedger.GetPendingAmount(currentReserveEvents
                    .Where(history => history.ReserveComponentId == component.Id))))
            .ToArray();

        return new ClaimDetailDto(
            claim.Id,
            claim.ClaimNumber,
            claim.Status,
            claim.AssignedHandlerId,
            claim.Policy is null
                ? null
                : new ClaimPolicyDto(claim.Policy.Id, claim.Policy.PolicyNumber, claim.Policy.ClientName, claim.Policy.Status),
            new ClaimLossEventDto(
                claim.LossEvent!.LossDate,
                claim.LossEvent.CauseOfLossCode,
                claim.LossEvent.Description,
                claim.LossEvent.LossLocation,
                claim.LossEvent.EstimatedLossAmount),
            claim.Parties.OrderBy(party => party.CreatedAt)
                .Select(party => new ClaimPartyDto(
                    party.Id, party.Role, party.PartyType, party.FirstName, party.LastName,
                    party.CompanyName, party.Email, party.Phone)).ToArray(),
            claim.RiskObjects.OrderBy(value => value.CreatedAt)
                .Select(value => new ClaimRiskObjectDto(value.Id, value.AssetType, value.Description, value.AssetReference)).ToArray(),
            reserves,
            reserves.Sum(reserve => reserve.CurrentBalance),
            claim.Documents.OrderByDescending(document => document.CreatedAt)
                .Select(document => new ClaimDocumentDto(
                    document.Id, document.FileName, document.ContentType, document.FileSizeBytes, document.DocumentType)).ToArray(),
            claim.ValidationIssues.OrderBy(issue => issue.CreatedAt)
                .Select(issue => new ClaimValidationIssueDto(
                    issue.Id, issue.Code, issue.Severity, issue.Message, issue.IsResolved,
                    issue.AcknowledgedBy, issue.AcknowledgedAt)).ToArray(),
            audit);
    }

    public async Task<PagedResult<ClaimAuditEventDto>?> GetClaimAuditAsync(
        Guid claimId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var claimExists = await dbContext.Claims.AsNoTracking().AnyAsync(
            claim => claim.Id == claimId, cancellationToken);
        if (!claimExists)
        {
            return null;
        }

        var query = dbContext.ClaimAuditLogs.AsNoTracking().Where(audit => audit.ClaimId == claimId);
        var totalCount = await query.CountAsync(cancellationToken);
        var skip = ((long)page - 1) * pageSize;
        if (skip > int.MaxValue)
        {
            return new PagedResult<ClaimAuditEventDto>([], page, pageSize, totalCount);
        }

        var items = await query
            .OrderByDescending(audit => audit.CreatedAt)
            .ThenByDescending(audit => audit.Id)
            .Skip((int)skip)
            .Take(pageSize)
            .Select(ToAuditDto())
            .ToListAsync(cancellationToken);
        return new PagedResult<ClaimAuditEventDto>(items, page, pageSize, totalCount);
    }

    private static System.Linq.Expressions.Expression<Func<ClaimAuditLog, ClaimAuditEventDto>> ToAuditDto() => audit =>
        new ClaimAuditEventDto(
            audit.Id, audit.EventType, audit.Description, audit.CreatedAt,
            audit.TriggeredBy, audit.RelatedEntityId, audit.OldValues, audit.NewValues, audit.CorrelationId);

}
