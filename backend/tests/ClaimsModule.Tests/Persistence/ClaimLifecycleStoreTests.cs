using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Persistence;
using ClaimsModule.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClaimsModule.Tests.Persistence;

public sealed class ClaimLifecycleStoreTests
{
    public static TheoryData<string, string, bool> AllowedTransitions => new()
    {
        { "Draft", "Open", false },
        { "Open", "UnderInvestigation", false },
        { "Open", "PendingPayment", true },
        { "Open", "Closed", false },
        { "Open", "Withdrawn", false },
        { "UnderInvestigation", "Open", false },
        { "UnderInvestigation", "PendingPayment", true },
        { "UnderInvestigation", "Closed", false },
        { "UnderInvestigation", "Withdrawn", false },
        { "PendingPayment", "Closed", false }
    };

    [Theory]
    [MemberData(nameof(AllowedTransitions))]
    public async Task Listed_transition_succeeds_when_its_conditions_are_satisfied(
        string from, string to, bool approvedReserveRequired)
    {
        await using var fixture = await Fixture.CreateAsync(from, claimant: true, approvedReserve: approvedReserveRequired);
        var command = new TransitionClaimStatusCommand(
            fixture.ClaimId,
            to,
            ReasonCode: to == "Withdrawn" ? "POLICYHOLDER_REQUEST" : null,
            LiabilityDetermined: from == "UnderInvestigation" && to == "PendingPayment");

        var result = await fixture.Store.TransitionAsync(
            command, fixture.ActorId, "handler", TestContext.Current.CancellationToken);

        Assert.Equal(to, result.Status);
        Assert.Equal(to, (await fixture.Context.Claims.SingleAsync(TestContext.Current.CancellationToken)).Status);
        var audit = Assert.Single(await fixture.Context.ClaimAuditLogs.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(to == "Closed" ? "CLAIM_CLOSED" : "STATUS_CHANGED", audit.EventType);
    }

    [Fact]
    public async Task Draft_open_is_blocked_by_unacknowledged_policy_period_warning()
    {
        await using var fixture = await Fixture.CreateAsync("Draft", claimant: true);
        fixture.Context.ClaimValidationIssues.Add(new ClaimValidationIssue
        {
            Id = Guid.NewGuid(), ClaimId = fixture.ClaimId, Code = FnolIssueCodes.PolicyPeriodMismatch,
            Severity = "Warning", Message = "Outside policy period."
        });
        await fixture.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var error = await Assert.ThrowsAsync<ClaimWorkflowValidationException>(() => fixture.Store.TransitionAsync(
            new TransitionClaimStatusCommand(fixture.ClaimId, "Open"), fixture.ActorId, "handler",
            TestContext.Current.CancellationToken));

        Assert.Contains(ClaimOpeningBlockers.PolicyPeriodWarningAcknowledgementRequired, error.Blockers);
        Assert.Equal("Draft", (await fixture.Context.Claims.SingleAsync(TestContext.Current.CancellationToken)).Status);
    }

    [Fact]
    public async Task Reopen_requires_supervisor_and_finishes_at_open_with_reopen_audit()
    {
        await using var fixture = await Fixture.CreateAsync("Closed", claimant: true);

        var result = await fixture.Store.TransitionAsync(
            new TransitionClaimStatusCommand(fixture.ClaimId, "Reopened", ReasonCode: "NEW_EVIDENCE"),
            fixture.ActorId, "supervisor", TestContext.Current.CancellationToken);

        Assert.Equal("Open", result.Status);
        Assert.Equal("Open", (await fixture.Context.Claims.SingleAsync(TestContext.Current.CancellationToken)).Status);
        var audit = Assert.Single(await fixture.Context.ClaimAuditLogs.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal("CLAIM_REOPENED", audit.EventType);
        Assert.Contains("NEW_EVIDENCE", audit.NewValues);
    }

    [Fact]
    public async Task Unlisted_transition_returns_role_valid_next_statuses()
    {
        await using var fixture = await Fixture.CreateAsync("Draft", claimant: true);

        var error = await Assert.ThrowsAsync<ClaimWorkflowValidationException>(() => fixture.Store.TransitionAsync(
            new TransitionClaimStatusCommand(fixture.ClaimId, "Closed"), fixture.ActorId, "handler",
            TestContext.Current.CancellationToken));

        Assert.Contains("Open", error.ValidNextStatuses);
        Assert.Equal("Draft", (await fixture.Context.Claims.SingleAsync(TestContext.Current.CancellationToken)).Status);
    }

    [Fact]
    public async Task Investigation_to_pending_payment_requires_liability_determination()
    {
        await using var fixture = await Fixture.CreateAsync("UnderInvestigation", claimant: true, approvedReserve: true);

        var error = await Assert.ThrowsAsync<ClaimWorkflowValidationException>(() => fixture.Store.TransitionAsync(
            new TransitionClaimStatusCommand(fixture.ClaimId, "PendingPayment", LiabilityDetermined: false),
            fixture.ActorId, "handler", TestContext.Current.CancellationToken));

        Assert.Contains(ClaimLifecycleBlockers.LiabilityMustBeDetermined, error.Blockers);
        Assert.Equal("UnderInvestigation", (await fixture.Context.Claims.SingleAsync(TestContext.Current.CancellationToken)).Status);
    }

    [Fact]
    public async Task Handler_cannot_reopen_closed_claim()
    {
        await using var fixture = await Fixture.CreateAsync("Closed", claimant: true);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => fixture.Store.TransitionAsync(
            new TransitionClaimStatusCommand(fixture.ClaimId, "Reopened", ReasonCode: "NEW_EVIDENCE"),
            fixture.ActorId, "handler", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Available_statuses_reflect_claim_state_and_authenticated_role()
    {
        await using var fixture = await Fixture.CreateAsync("Closed", claimant: true);

        var handlerStatuses = await fixture.Store.GetValidNextStatusesAsync(
            fixture.ClaimId, "handler", TestContext.Current.CancellationToken);
        var supervisorStatuses = await fixture.Store.GetValidNextStatusesAsync(
            fixture.ClaimId, "supervisor", TestContext.Current.CancellationToken);

        Assert.Empty(handlerStatuses.ValidNextStatuses);
        Assert.Equal("Closed", supervisorStatuses.CurrentStatus);
        Assert.Equal(["Reopened"], supervisorStatuses.ValidNextStatuses);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private Fixture(ClaimsDbContext context, Guid claimId, Guid actorId)
        {
            Context = context;
            ClaimId = claimId;
            ActorId = actorId;
            Store = new EfClaimLifecycleStore(context, new EfAuditLogService(context));
        }

        public ClaimsDbContext Context { get; }
        public Guid ClaimId { get; }
        public Guid ActorId { get; }
        public EfClaimLifecycleStore Store { get; }

        public static async Task<Fixture> CreateAsync(string status, bool claimant, bool approvedReserve = false)
        {
            var organisationId = ReferenceSeedData.OrganisationId;
            var options = new DbContextOptionsBuilder<ClaimsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            var context = new ClaimsDbContext(options, new TestOrganisationContext(organisationId));
            var claimId = Guid.NewGuid();
            var claim = new Claim
            {
                Id = claimId,
                OrganisationId = organisationId,
                ClaimNumber = "CLM-TEST",
                Status = status
            };
            if (claimant)
            {
                claim.Parties.Add(new ClaimParty
                {
                    Id = Guid.NewGuid(), OrganisationId = organisationId, ClaimId = claimId,
                    Role = "Claimant", PartyType = "Person", FirstName = "Example", LastName = "Claimant"
                });
            }
            if (approvedReserve)
            {
                var componentId = Guid.NewGuid();
                claim.ReserveComponents.Add(new ClaimReserveComponent
                {
                    Id = componentId, OrganisationId = organisationId, ClaimId = claimId,
                    ComponentType = "Indemnity", CurrentAmount = 100m,
                    History =
                    {
                        new ReserveHistory
                        {
                            Id = Guid.NewGuid(), OrganisationId = organisationId, ClaimId = claimId,
                            ReserveTransactionId = Guid.NewGuid(),
                            ReserveComponentId = componentId, ChangeSequence = 1, Amount = 100m,
                            PreviousAmount = 0m, NewAmount = 100m, ChangeReason = "Approved",
                            ChangedBy = Guid.NewGuid(), Status = "Approved"
                        }
                    }
                });
            }
            context.Claims.Add(claim);
            context.ClaimStatusTransitions.AddRange(ReferenceSeedData.StatusTransitions);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            return new Fixture(context, claimId, Guid.NewGuid());
        }

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private sealed class TestOrganisationContext(Guid organisationId) : IOrganisationContext
    {
        public Guid OrganisationId => organisationId;
    }
}
