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
        Assert.True(await fixture.Context.ClaimValidationIssues.AnyAsync(
            value => value.Id == fixture.IssueId, TestContext.Current.CancellationToken));
        Assert.Equal(2, await fixture.Context.ClaimAuditLogs.CountAsync(
            value => value.ClaimId == fixture.ClaimId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Recheck_deletes_issue_when_current_claim_facts_no_longer_trigger_it_and_audits_change()
    {
        await using var fixture = await StoreFixture.CreateAsync();
        var actorId = Guid.NewGuid();
        var checkedAt = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var store = new EfValidationAcknowledgementStore(fixture.Context, new EfAuditLogService(fixture.Context));

        var result = await store.RecheckIssueAsync(
            fixture.ClaimId, fixture.IssueId, actorId, checkedAt, TestContext.Current.CancellationToken);

        Assert.Equal(fixture.IssueId, result.IssueId);
        Assert.True(result.Deleted);
        Assert.False(await fixture.Context.ClaimValidationIssues.AnyAsync(
            issue => issue.Id == fixture.IssueId, TestContext.Current.CancellationToken));
        var deletedIssue = await fixture.Context.ClaimValidationIssues.IgnoreQueryFilters().SingleAsync(
            issue => issue.Id == fixture.IssueId, TestContext.Current.CancellationToken);
        Assert.True(deletedIssue.IsDeleted);
        var audit = await fixture.Context.ClaimAuditLogs.SingleAsync(
            entry => entry.EventType == "VALIDATION_ISSUE_DELETED", TestContext.Current.CancellationToken);
        Assert.Equal(actorId, audit.TriggeredBy);
        Assert.Equal(fixture.IssueId, audit.RelatedEntityId);
    }

    [Fact]
    public async Task Recheck_keeps_issue_when_current_claim_facts_still_trigger_it()
    {
        await using var fixture = await StoreFixture.CreateAsync();
        var policy = await fixture.Context.Policies.SingleAsync(
            value => value.Id == fixture.PolicyId, TestContext.Current.CancellationToken);
        policy.ExpirationDate = new DateOnly(2026, 4, 1);
        await fixture.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        fixture.Context.ChangeTracker.Clear();
        var store = new EfValidationAcknowledgementStore(fixture.Context, new EfAuditLogService(fixture.Context));

        var result = await store.RecheckIssueAsync(
            fixture.ClaimId,
            fixture.IssueId,
            Guid.NewGuid(),
            new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero),
            TestContext.Current.CancellationToken);

        Assert.False(result.Deleted);
        Assert.True(await fixture.Context.ClaimValidationIssues.AnyAsync(
            value => value.Id == fixture.IssueId, TestContext.Current.CancellationToken));
        Assert.Equal(1, await fixture.Context.ClaimAuditLogs.CountAsync(
            value => value.ClaimId == fixture.ClaimId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Recheck_resolves_critical_claimant_issue_after_claimant_is_added()
    {
        await using var fixture = await StoreFixture.CreateAsync();
        var existingClaimant = await fixture.Context.ClaimParties.SingleAsync(
            value => value.ClaimId == fixture.ClaimId && value.Role == "Claimant",
            TestContext.Current.CancellationToken);
        fixture.Context.ClaimParties.Remove(existingClaimant);
        var issue = new ClaimValidationIssue
        {
            Id = Guid.NewGuid(), ClaimId = fixture.ClaimId,
            Code = FnolIssueCodes.ClaimantMissing, Severity = ValidationSeverities.Critical,
            Message = "At least one Claimant is required before opening the claim."
        };
        fixture.Context.ClaimValidationIssues.Add(issue);
        await fixture.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        fixture.Context.ClaimParties.Add(new ClaimParty
        {
            Id = Guid.NewGuid(), ClaimId = fixture.ClaimId, Role = "Claimant", PartyType = "Person",
            FirstName = "New", LastName = "Claimant"
        });
        await fixture.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        fixture.Context.ChangeTracker.Clear();
        var store = new EfValidationAcknowledgementStore(fixture.Context, new EfAuditLogService(fixture.Context));

        var result = await store.RecheckIssueAsync(
            fixture.ClaimId,
            issue.Id,
            Guid.NewGuid(),
            new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero),
            TestContext.Current.CancellationToken);

        Assert.True(result.Deleted);
        var deletedIssue = await fixture.Context.ClaimValidationIssues.IgnoreQueryFilters().SingleAsync(
            value => value.Id == issue.Id, TestContext.Current.CancellationToken);
        Assert.True(deletedIssue.IsDeleted);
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
