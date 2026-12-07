using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policy;
using ClaimsModule.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClaimsModule.Tests.Persistence;

public sealed class ClaimReadStoreTests
{
    [Fact]
    public async Task List_filters_by_status_cause_policy_dates_and_search_and_returns_paged_summary()
    {
        await using var fixture = await StoreFixture.CreateAsync();
        var store = new EfClaimReadStore(fixture.Context);

        var page = await store.ListClaimsAsync(new ListClaimsQuery(
            Page: 1, PageSize: 1, Status: "Draft", DateFrom: new DateOnly(2026, 5, 1),
            DateTo: new DateOnly(2026, 5, 31), AssignedHandlerId: fixture.HandlerId,
            CauseOfLossCode: "COL-FIRE", PolicyId: fixture.PolicyId, Search: "CLM-2026"),
            TestContext.Current.CancellationToken);

        Assert.Equal(1, page.TotalCount);
        var summary = Assert.Single(page.Items);
        Assert.Equal("CLM-2026-0000001", summary.ClaimNumber);
        Assert.Equal("Example Client", summary.ClientName);
        Assert.Equal("POL-1", summary.PolicyNumber);
        Assert.Equal(125m, summary.TotalReserves);
    }

    [Fact]
    public async Task Detail_includes_parties_risk_reserve_documents_issues_and_recent_audit()
    {
        await using var fixture = await StoreFixture.CreateAsync();
        var store = new EfClaimReadStore(fixture.Context);

        var detail = await store.GetClaimDetailAsync(fixture.ClaimId, TestContext.Current.CancellationToken);

        var claimDetail = Assert.IsType<ClaimDetailDto>(detail);
        Assert.Single(claimDetail.Parties);
        Assert.Single(claimDetail.RiskObjects);
        Assert.Equal(125m, Assert.Single(claimDetail.ReserveSummary).CurrentBalance);
        Assert.Equal(50m, Assert.Single(claimDetail.ReserveSummary).PendingAmount);
        Assert.Single(claimDetail.Documents);
        Assert.Single(claimDetail.ValidationIssues);
        Assert.Single(claimDetail.RecentAudit);
    }

    [Fact]
    public async Task Audit_pages_are_reverse_chronological_and_tenant_scoped()
    {
        await using var fixture = await StoreFixture.CreateAsync(auditCount: 3);
        await fixture.AddOtherTenantAuditAsync();
        var store = new EfClaimReadStore(fixture.Context);

        var page = await store.GetClaimAuditAsync(fixture.ClaimId, 1, 2, TestContext.Current.CancellationToken);

        var auditPage = Assert.IsType<PagedResult<ClaimAuditEventDto>>(page);
        Assert.Equal(3, auditPage.TotalCount);
        Assert.Equal(2, auditPage.Items.Count);
        Assert.True(auditPage.Items[0].CreatedAt >= auditPage.Items[1].CreatedAt);
        Assert.Equal("EVENT_2", auditPage.Items[0].EventType);
        Assert.Equal("EVENT_1", auditPage.Items[1].EventType);
    }

    [Fact]
    public async Task Warning_acknowledgement_retains_issue_and_writes_audit()
    {
        await using var fixture = await StoreFixture.CreateAsync();
        var userId = Guid.NewGuid();
        var store = new EfValidationAcknowledgementStore(fixture.Context, new EfAuditLogService(fixture.Context));
        var acknowledgedAt = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        var issue = await store.AcknowledgeWarningAsync(
            fixture.ClaimId, fixture.IssueId, userId, acknowledgedAt, TestContext.Current.CancellationToken);

        Assert.Equal(userId, issue.AcknowledgedBy);
        Assert.Equal(acknowledgedAt, issue.AcknowledgedAt);
        Assert.False(issue.IsResolved);
        Assert.True(await fixture.Context.ClaimValidationIssues.AnyAsync(
            value => value.Id == fixture.IssueId, TestContext.Current.CancellationToken));
        Assert.Equal(2, await fixture.Context.ClaimAuditLogs.CountAsync(
            value => value.ClaimId == fixture.ClaimId, TestContext.Current.CancellationToken));
    }

    private sealed class StoreFixture : IAsyncDisposable
    {
        private StoreFixture(
            ClaimsDbContext context,
            DbContextOptions<ClaimsDbContext> options,
            Guid claimId,
            Guid policyId,
            Guid handlerId)
        {
            Context = context;
            Options = options;
            ClaimId = claimId;
            PolicyId = policyId;
            HandlerId = handlerId;
        }

        public ClaimsDbContext Context { get; }
        private DbContextOptions<ClaimsDbContext> Options { get; }
        public Guid ClaimId { get; }
        public Guid PolicyId { get; }
        public Guid HandlerId { get; }
        public Guid IssueId { get; init; }

        public static async Task<StoreFixture> CreateAsync(int auditCount = 1)
        {
            var organisationId = Guid.NewGuid();
            var options = new DbContextOptionsBuilder<ClaimsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            var context = new ClaimsDbContext(options, new TestOrganisationContext(organisationId));
            var claimId = Guid.NewGuid();
            var policyId = Guid.NewGuid();
            var handlerId = Guid.NewGuid();
            var policy = new Policy
            {
                Id = policyId, PolicyNumber = "POL-1", ClientName = "Example Client",
                EffectiveDate = new DateOnly(2026, 1, 1), ExpirationDate = new DateOnly(2026, 12, 31), Status = "Active"
            };
            var component = new ClaimReserveComponent
            {
                Id = Guid.NewGuid(), ClaimId = claimId, ComponentType = ReserveComponents.Indemnity, CurrentAmount = 125m
            };
            component.History.Add(new ReserveHistory
            {
                Id = Guid.NewGuid(), ClaimId = claimId, ReserveComponentId = component.Id,
                ReserveTransactionId = Guid.NewGuid(),
                ChangeSequence = 1, Amount = 50m, PreviousAmount = 125m, NewAmount = 125m,
                ChangeReason = "Pending increase", ChangedBy = Guid.NewGuid(), Status = "PendingApproval",
                PostingStatus = "Pending", IdempotencyKey = "test-reserve-pending"
            });
            var claim = new Claim
            {
                Id = claimId, ClaimNumber = "CLM-2026-0000001", Status = "Draft", PolicyId = policyId,
                Policy = policy, AssignedHandlerId = handlerId,
                LossEvent = new LossEvent
                {
                    Id = Guid.NewGuid(), LossDate = new DateOnly(2026, 5, 15), CauseOfLossCode = "COL-FIRE",
                    Description = "Example loss", LossLocation = "Site", ClaimId = claimId
                }
            };
            claim.Parties.Add(new ClaimParty
            {
                Id = Guid.NewGuid(), ClaimId = claimId, Role = "Claimant", PartyType = "Person",
                FirstName = "Ari", LastName = "Example"
            });
            claim.RiskObjects.Add(new ClaimRiskObject
            {
                Id = Guid.NewGuid(), ClaimId = claimId, AssetType = "Property", Description = "Building"
            });
            claim.ReserveComponents.Add(component);
            claim.Documents.Add(new ClaimDocument
            {
                Id = Guid.NewGuid(), ClaimId = claimId, FileName = "report.pdf", StorageProvider = "local",
                StorageKey = "org/claim/report.pdf", ContentType = "application/pdf", FileSizeBytes = 100
            });
            var issue = new ClaimValidationIssue
            {
                Id = Guid.NewGuid(), ClaimId = claimId, Code = FnolIssueCodes.PolicyPeriodMismatch,
                Severity = ValidationSeverities.Warning, Message = "Outside policy period."
            };
            claim.ValidationIssues.Add(issue);
            context.Claims.Add(claim);
            for (var index = 0; index < auditCount; index++)
            {
                context.ClaimAuditLogs.Add(new ClaimAuditLog
                {
                    Id = Guid.Parse($"00000000-0000-0000-0000-{index + 1:000000000000}"),
                    ClaimId = claimId, EventType = $"EVENT_{index}", Description = $"Event {index}"
                });
            }

            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            context.ChangeTracker.Clear();
            var fixture = new StoreFixture(context, options, claimId, policyId, handlerId) { IssueId = issue.Id };
            return fixture;
        }

        public async Task AddOtherTenantAuditAsync()
        {
            await using var otherTenant = new ClaimsDbContext(Options, new TestOrganisationContext(Guid.NewGuid()));
            otherTenant.ClaimAuditLogs.Add(new ClaimAuditLog
            {
                Id = Guid.NewGuid(), ClaimId = ClaimId, EventType = "OTHER_TENANT", Description = "Not visible"
            });
            await otherTenant.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        public ValueTask DisposeAsync() => Context.DisposeAsync();

        private sealed class TestOrganisationContext(Guid organisationId) : IOrganisationContext
        {
            public Guid OrganisationId => organisationId;
        }
    }
}
