using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Persistence;
using ClaimsModule.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClaimsModule.Tests.Persistence;

public sealed class ReserveStoreTests
{
    [Fact]
    public async Task Reserve_creation_requires_a_linked_policy()
    {
        await using var fixture = await Fixture.CreateAsync(policyLinked: false);

        var error = await Assert.ThrowsAsync<ReserveWorkflowValidationException>(() => fixture.Store.CreateAsync(
            new CreateReserveCommand(fixture.ClaimId, "Indemnity", 100m, "Initial estimate"),
            fixture.HandlerId, "handler", DateTimeOffset.UtcNow, TestContext.Current.CancellationToken));

        Assert.Contains("POLICY_REQUIRED", error.Blockers);
        Assert.Empty(await fixture.Context.ReserveHistoryEntries.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Ten_thousand_dollar_transaction_is_approved_and_updates_balance()
    {
        await using var fixture = await Fixture.CreateAsync();

        var result = await fixture.Store.CreateAsync(
            new CreateReserveCommand(fixture.ClaimId, "indemnity", 10_000m, "Opening estimate"),
            fixture.HandlerId, "handler", DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        var entry = Assert.Single(await fixture.Context.ReserveHistoryEntries.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(result.ReserveId, entry.ReserveTransactionId);
        Assert.Equal("Approved", entry.Status);
        Assert.Equal(10_000m, result.CurrentBalance);
        Assert.Single(await fixture.Context.ReservePostingProjections.ToListAsync(TestContext.Current.CancellationToken));
        var outbox = Assert.Single(await fixture.Context.ReservePostingOutboxItems.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(entry.Id, outbox.ReserveHistoryId);
        Assert.Equal(entry.ReserveTransactionId, outbox.ReserveTransactionId);
        Assert.Equal(fixture.ClaimId, outbox.ClaimId);
        Assert.Equal(entry.IdempotencyKey, outbox.IdempotencyKey);
        Assert.Equal(2, await fixture.Context.ClaimAuditLogs.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Transaction_over_hundred_thousand_requires_manager_to_submit()
    {
        await using var fixture = await Fixture.CreateAsync();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => fixture.Store.CreateAsync(
            new CreateReserveCommand(fixture.ClaimId, "Indemnity", 100_000.01m, "Large estimate"),
            fixture.HandlerId, "supervisor", DateTimeOffset.UtcNow, TestContext.Current.CancellationToken));

        Assert.Empty(await fixture.Context.ReserveHistoryEntries.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(10_000.01, "supervisor")]
    [InlineData(100_000, "supervisor")]
    [InlineData(100_000.01, "manager")]
    public async Task Threshold_transactions_are_pending_at_the_required_authority(decimal amount, string role)
    {
        await using var fixture = await Fixture.CreateAsync();

        var result = await fixture.Store.CreateAsync(
            new CreateReserveCommand(fixture.ClaimId, "Expense", amount, "Threshold case"),
            fixture.HandlerId, role, DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        Assert.Equal("PendingApproval", result.Status);
        Assert.Equal(0m, result.CurrentBalance);
    }

    [Fact]
    public async Task Negative_recovery_uses_absolute_authority_and_reduces_balance_when_approved()
    {
        await using var fixture = await Fixture.CreateAsync();
        var pending = await fixture.Store.CreateAsync(
            new CreateReserveCommand(fixture.ClaimId, "SubrogationRecoverable", -100_000.01m, "Recovery estimate"),
            fixture.HandlerId, "manager", DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        var approved = await fixture.Store.ApproveAsync(
            fixture.ClaimId, pending.ReserveId, Guid.NewGuid(), "manager", DateTimeOffset.UtcNow,
            TestContext.Current.CancellationToken);

        Assert.Equal("Approved", approved.Status);
        Assert.Equal(-100_000.01m, approved.CurrentBalance);
    }

    [Fact]
    public async Task Pending_approval_then_approval_appends_event_and_updates_balance()
    {
        await using var fixture = await Fixture.CreateAsync();
        var submitterId = Guid.NewGuid();
        var approverId = Guid.NewGuid();
        var pending = await fixture.Store.CreateAsync(
            new CreateReserveCommand(fixture.ClaimId, "Expense", 50_000m, "Repair estimate"),
            submitterId, "supervisor", DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        Assert.Equal("PendingApproval", pending.Status);
        Assert.Equal(0m, pending.CurrentBalance);
        Assert.Empty(await fixture.Context.ReservePostingProjections.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await fixture.Context.ReservePostingOutboxItems.ToListAsync(TestContext.Current.CancellationToken));

        var approved = await fixture.Store.ApproveAsync(
            fixture.ClaimId, pending.ReserveId, approverId, "manager", DateTimeOffset.UtcNow,
            TestContext.Current.CancellationToken);

        Assert.Equal("Approved", approved.Status);
        Assert.Equal(50_000m, approved.CurrentBalance);
        var events = await fixture.Context.ReserveHistoryEntries.OrderBy(value => value.ChangeSequence)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, events.Count);
        Assert.Equal(events[0].ReserveTransactionId, events[1].ReserveTransactionId);
        Assert.Equal("PendingApproval", events[0].Status);
        Assert.Equal("Approved", events[1].Status);
        Assert.Single(await fixture.Context.ReservePostingProjections.ToListAsync(TestContext.Current.CancellationToken));
        var outbox = Assert.Single(await fixture.Context.ReservePostingOutboxItems.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(events[1].Id, outbox.ReserveHistoryId);
        Assert.Equal(events[1].IdempotencyKey, outbox.IdempotencyKey);
    }

    [Fact]
    public async Task Self_approval_returns_required_message_and_does_not_change_history()
    {
        await using var fixture = await Fixture.CreateAsync();
        var pending = await fixture.Store.CreateAsync(
            new CreateReserveCommand(fixture.ClaimId, "Expense", 50_000m, "Repair estimate"),
            fixture.HandlerId, "supervisor", DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        var error = await Assert.ThrowsAsync<ReserveWorkflowValidationException>(() => fixture.Store.ApproveAsync(
            fixture.ClaimId, pending.ReserveId, fixture.HandlerId, "manager", DateTimeOffset.UtcNow,
            TestContext.Current.CancellationToken));

        Assert.Contains(error.Errors, value => value.ErrorMessage == "Self-approval is not permitted.");
        Assert.Single(await fixture.Context.ReserveHistoryEntries.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Rejection_and_retraction_append_terminal_events_without_affecting_balance()
    {
        await using var fixture = await Fixture.CreateAsync();
        var rejected = await fixture.Store.CreateAsync(
            new CreateReserveCommand(fixture.ClaimId, "Expense", 50_000m, "Repair estimate"),
            fixture.HandlerId, "supervisor", DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
        var rejection = await fixture.Store.RejectAsync(
            fixture.ClaimId, rejected.ReserveId, "Insufficient documentation", Guid.NewGuid(), "manager",
            DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
        var cancelled = await fixture.Store.CreateAsync(
            new CreateReserveCommand(fixture.ClaimId, "ALAE", 50_000m, "Legal estimate"),
            fixture.HandlerId, "supervisor", DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
        var retraction = await fixture.Store.RetractAsync(
            fixture.ClaimId, cancelled.ReserveId, fixture.HandlerId, DateTimeOffset.UtcNow,
            TestContext.Current.CancellationToken);

        Assert.Equal("Rejected", rejection.Status);
        Assert.Equal("Cancelled", retraction.Status);
        Assert.Equal(0m, rejection.CurrentBalance);
        Assert.Equal(0m, retraction.CurrentBalance);
        Assert.Equal(4, await fixture.Context.ReserveHistoryEntries.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal("Insufficient documentation", (await fixture.Context.ReserveHistoryEntries
            .SingleAsync(value => value.ReserveTransactionId == rejected.ReserveId && value.Status == "Rejected",
                TestContext.Current.CancellationToken)).RejectionReason);
    }

    [Fact]
    public async Task Manager_override_must_be_set_before_aggregate_crossing()
    {
        await using var fixture = await Fixture.CreateAsync(approvedBalance: 9_500_000m);
        var largeReserve = new CreateReserveCommand(fixture.ClaimId, "Indemnity", 1_000_000m, "Catastrophe estimate");

        var warning = await Assert.ThrowsAsync<ReserveWorkflowValidationException>(() => fixture.Store.CreateAsync(
            largeReserve, fixture.HandlerId, "manager", DateTimeOffset.UtcNow, TestContext.Current.CancellationToken));
        Assert.Contains(ReserveAggregateBlockers.ManagerOverrideRequired, warning.Blockers);
        Assert.Single(await fixture.Context.ReserveHistoryEntries.ToListAsync(TestContext.Current.CancellationToken));

        await fixture.Store.SetOverrideAsync(fixture.ClaimId, "Catastrophe authority", Guid.NewGuid(), "manager",
            TestContext.Current.CancellationToken);
        var pending = await fixture.Store.CreateAsync(
            largeReserve, fixture.HandlerId, "manager", DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
        var approved = await fixture.Store.ApproveAsync(
            fixture.ClaimId, pending.ReserveId, Guid.NewGuid(), "manager", DateTimeOffset.UtcNow,
            TestContext.Current.CancellationToken);

        Assert.True(approved.AggregateLimitExceeded);
        Assert.Equal(10_500_000m, approved.ProjectedAggregate);
        Assert.Equal(1_000_000m, approved.CurrentBalance);
    }

    [Fact]
    public async Task Non_manager_cannot_set_aggregate_override()
    {
        await using var fixture = await Fixture.CreateAsync();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => fixture.Store.SetOverrideAsync(
            fixture.ClaimId, "Reason", fixture.HandlerId, "supervisor", TestContext.Current.CancellationToken));

        Assert.False((await fixture.Context.Claims.SingleAsync(TestContext.Current.CancellationToken)).ReserveOverrideEnabled);
        Assert.Empty(await fixture.Context.ClaimAuditLogs.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task List_and_history_expose_latest_transaction_state_without_losing_prior_event()
    {
        await using var fixture = await Fixture.CreateAsync();
        var pending = await fixture.Store.CreateAsync(
            new CreateReserveCommand(fixture.ClaimId, "Expense", 50_000m, "Repair estimate"),
            fixture.HandlerId, "supervisor", DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
        await fixture.Store.RejectAsync(fixture.ClaimId, pending.ReserveId, "Not covered", Guid.NewGuid(), "manager",
            DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        var reserves = await fixture.Store.ListAsync(fixture.ClaimId, TestContext.Current.CancellationToken);
        var history = await fixture.Store.GetHistoryAsync(fixture.ClaimId, 1, 10, TestContext.Current.CancellationToken);

        Assert.Equal("Rejected", Assert.Single(Assert.IsType<ReserveListDto>(reserves).Transactions).Status);
        Assert.Equal(0m, Assert.Single(reserves.Components).PendingAmount);
        Assert.Equal(2, Assert.IsType<PagedResult<ReserveHistoryItemDto>>(history).TotalCount);
        Assert.Equal("Rejected", history.Items[0].Status);
        Assert.Equal("PendingApproval", history.Items[1].Status);
    }

    [Fact]
    public async Task Failed_posting_retry_resets_outbox_projection_and_audits_with_original_key()
    {
        await using var fixture = await Fixture.CreateAsync();
        var transactionId = Guid.NewGuid();
        var historyId = Guid.NewGuid();
        var componentId = Guid.NewGuid();
        const string key = "Reserve:retry-test:Change:1";
        fixture.Context.ClaimReserveComponents.Add(new ClaimReserveComponent
        {
            Id = componentId, OrganisationId = ReferenceSeedData.OrganisationId,
            ClaimId = fixture.ClaimId, ComponentType = "Indemnity", CurrentAmount = 100m
        });
        fixture.Context.ReserveHistoryEntries.Add(new ReserveHistory
        {
            Id = historyId, OrganisationId = ReferenceSeedData.OrganisationId,
            ReserveTransactionId = transactionId, ClaimId = fixture.ClaimId, ReserveComponentId = componentId,
            ChangeSequence = 1, Amount = 100m, PreviousAmount = 0m, NewAmount = 100m,
            ChangeReason = "Approved reserve", ChangedBy = fixture.HandlerId, Status = "Approved",
            IdempotencyKey = key
        });
        fixture.Context.ReservePostingProjections.Add(new ReservePostingProjection
        {
            Id = Guid.NewGuid(), OrganisationId = ReferenceSeedData.OrganisationId,
            ReserveHistoryId = historyId, PostingStatus = "Failed", PostingJobId = "failed-job",
            FailureDetails = "Synthetic posting failure", CompletedAt = DateTimeOffset.UtcNow
        });
        fixture.Context.ReservePostingOutboxItems.Add(new ReservePostingOutboxItem
        {
            Id = Guid.NewGuid(), OrganisationId = ReferenceSeedData.OrganisationId,
            ReserveHistoryId = historyId, ReserveTransactionId = transactionId, ClaimId = fixture.ClaimId,
            ChangeSequence = 1, IdempotencyKey = key, DispatchAttempts = 1,
            DispatchedAt = DateTimeOffset.UtcNow, HangfireJobId = "failed-job"
        });
        await fixture.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        var now = DateTimeOffset.UtcNow;
        var outbox = new EfReservePostingOutboxStore(fixture.Context, new EfAuditLogService(fixture.Context));
        await outbox.RetryFailedPostingAsync(fixture.ClaimId, transactionId, fixture.HandlerId, now,
            TestContext.Current.CancellationToken);
        await outbox.RetryFailedPostingAsync(fixture.ClaimId, transactionId, fixture.HandlerId, now,
            TestContext.Current.CancellationToken);

        var ready = Assert.Single(await outbox.GetReadyAsync(now, 10, TestContext.Current.CancellationToken));
        Assert.Equal(key, ready.IdempotencyKey);
        Assert.Equal(historyId, ready.ReserveHistoryId);
        var projection = await fixture.Context.ReservePostingProjections.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Pending", projection.PostingStatus);
        Assert.Null(projection.FailureDetails);
        var audit = await fixture.Context.ClaimAuditLogs.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal("GL_POSTING_RETRY_REQUESTED", audit.EventType);
        Assert.Equal(transactionId, audit.RelatedEntityId);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private Fixture(ClaimsDbContext context, Guid claimId, Guid handlerId)
        {
            Context = context;
            ClaimId = claimId;
            HandlerId = handlerId;
            Store = new EfReserveStore(context, new EfAuditLogService(context));
        }

        public ClaimsDbContext Context { get; }
        public Guid ClaimId { get; }
        public Guid HandlerId { get; }
        public EfReserveStore Store { get; }

        public static async Task<Fixture> CreateAsync(bool policyLinked = true, decimal approvedBalance = 0m)
        {
            var organisationId = ReferenceSeedData.OrganisationId;
            var options = new DbContextOptionsBuilder<ClaimsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            var context = new ClaimsDbContext(options, new TestOrganisationContext(organisationId));
            var claimId = Guid.NewGuid();
            var handlerId = Guid.NewGuid();
            var claim = new Claim
            {
                Id = claimId,
                OrganisationId = organisationId,
                ClaimNumber = "CLM-RESERVE-TEST",
                PolicyId = policyLinked ? ReferenceSeedData.Policies[0].Id : null
            };
            if (approvedBalance != 0m)
            {
                var componentId = Guid.NewGuid();
                var transactionId = Guid.NewGuid();
                claim.ReserveComponents.Add(new ClaimReserveComponent
                {
                    Id = componentId,
                    OrganisationId = organisationId,
                    ClaimId = claimId,
                    ComponentType = "Expense",
                    CurrentAmount = approvedBalance,
                    History =
                    {
                        new ReserveHistory
                        {
                            Id = Guid.NewGuid(), OrganisationId = organisationId,
                            ReserveTransactionId = transactionId, ClaimId = claimId,
                            ReserveComponentId = componentId, ChangeSequence = 1,
                            Amount = approvedBalance, PreviousAmount = 0m, NewAmount = approvedBalance,
                            ChangeReason = "Existing approved balance", ChangedBy = handlerId,
                            Status = "Approved", PostingStatus = "Posted",
                            IdempotencyKey = $"Reserve:{transactionId}:Change:1"
                        }
                    }
                });
            }
            context.Claims.Add(claim);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            return new Fixture(context, claimId, handlerId);
        }

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private sealed class TestOrganisationContext(Guid organisationId) : IOrganisationContext
    {
        public Guid OrganisationId => organisationId;
    }
}
