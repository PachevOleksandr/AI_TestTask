using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Persistence;
using ClaimsModule.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClaimsModule.Tests.Persistence;

public sealed class ReservePostingJobHandlerTests
{
    [Fact]
    public async Task Posting_is_idempotent_and_records_simulated_journal_once()
    {
        await using var fixture = await Fixture.CreateAsync();

        await fixture.Handler.HandleAsync(
            fixture.OrganisationId, fixture.ReserveId, fixture.HistoryId, fixture.ClaimId,
            fixture.IdempotencyKey, "hangfire-job-1", TestContext.Current.CancellationToken);
        await fixture.Handler.HandleAsync(
            fixture.OrganisationId, fixture.ReserveId, fixture.HistoryId, fixture.ClaimId,
            fixture.IdempotencyKey, "hangfire-job-2", TestContext.Current.CancellationToken);

        var projection = await fixture.Context.ReservePostingProjections.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Posted", projection.PostingStatus);
        Assert.Equal("hangfire-job-1", projection.PostingJobId);
        Assert.Equal("Change in Outstanding Reserves", projection.DebitAccount);
        Assert.Equal("Outstanding Loss Reserves", projection.CreditAccount);
        Assert.Equal(12_345.67m, projection.PostedAmount);
        Assert.NotNull(projection.CompletedAt);
        var audit = Assert.Single(await fixture.Context.ClaimAuditLogs.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal("GL_POSTING_SIMULATED", audit.EventType);
        Assert.Equal(fixture.ReserveId, audit.RelatedEntityId);
        Assert.Contains("12,345.67", audit.Description);
        Assert.Equal("Approved", (await fixture.Context.ReserveHistoryEntries.SingleAsync(
            TestContext.Current.CancellationToken)).Status);
    }

    [Fact]
    public async Task Final_failure_marks_projection_and_adds_only_one_failure_audit()
    {
        await using var fixture = await Fixture.CreateAsync();

        await fixture.Handler.MarkFinalFailureAsync(
            fixture.OrganisationId, fixture.ReserveId, fixture.HistoryId, fixture.ClaimId,
            fixture.IdempotencyKey, "hangfire-job-1", "InvalidOperationException: simulated failure",
            TestContext.Current.CancellationToken);
        await fixture.Handler.MarkFinalFailureAsync(
            fixture.OrganisationId, fixture.ReserveId, fixture.HistoryId, fixture.ClaimId,
            fixture.IdempotencyKey, "hangfire-job-2", "InvalidOperationException: simulated failure",
            TestContext.Current.CancellationToken);

        var projection = await fixture.Context.ReservePostingProjections.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Failed", projection.PostingStatus);
        Assert.Equal("hangfire-job-1", projection.PostingJobId);
        Assert.Equal("InvalidOperationException: simulated failure", projection.FailureDetails);
        var audit = Assert.Single(await fixture.Context.ClaimAuditLogs.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal("GL_POSTING_FAILED", audit.EventType);
    }

    [Fact]
    public async Task Posting_rejects_an_idempotency_key_that_does_not_match_the_approved_event()
    {
        await using var fixture = await Fixture.CreateAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Handler.HandleAsync(
            fixture.OrganisationId, fixture.ReserveId, fixture.HistoryId, fixture.ClaimId,
            "wrong-key", "hangfire-job-1", TestContext.Current.CancellationToken));

        Assert.Equal("Pending", (await fixture.Context.ReservePostingProjections.SingleAsync(
            TestContext.Current.CancellationToken)).PostingStatus);
        Assert.Empty(await fixture.Context.ClaimAuditLogs.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Hangfire_retry_policy_marks_failure_only_after_ten_retries()
    {
        var method = typeof(ClaimsModule.Infrastructure.ReservePostingJob)
            .GetMethod(nameof(ClaimsModule.Infrastructure.ReservePostingJob.ExecuteAsync));
        var retry = Assert.Single(method!.GetCustomAttributes(typeof(Hangfire.AutomaticRetryAttribute), false))
            as Hangfire.AutomaticRetryAttribute;

        Assert.NotNull(retry);
        Assert.Equal(10, retry.Attempts);
        Assert.Equal(Hangfire.AttemptsExceededAction.Fail, retry.OnAttemptsExceeded);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private Fixture(
            ClaimsDbContext context, MutableOrganisationContext organisationContext,
            EfReservePostingJobHandler handler, Guid claimId, Guid reserveId, Guid historyId)
        {
            Context = context;
            OrganisationContext = organisationContext;
            Handler = handler;
            ClaimId = claimId;
            ReserveId = reserveId;
            HistoryId = historyId;
        }

        private const string TestIdempotencyKey = "Reserve:reserve-transaction:Change:2";
        public string IdempotencyKey => TestIdempotencyKey;
        public Guid OrganisationId => ReferenceSeedData.OrganisationId;
        public ClaimsDbContext Context { get; }
        public MutableOrganisationContext OrganisationContext { get; }
        public EfReservePostingJobHandler Handler { get; }
        public Guid ClaimId { get; }
        public Guid ReserveId { get; }
        public Guid HistoryId { get; }

        public static async Task<Fixture> CreateAsync()
        {
            var organisationContext = new MutableOrganisationContext(ReferenceSeedData.OrganisationId);
            var options = new DbContextOptionsBuilder<ClaimsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            var context = new ClaimsDbContext(options, organisationContext);
            var claimId = Guid.NewGuid();
            var reserveId = Guid.NewGuid();
            var historyId = Guid.NewGuid();
            var componentId = Guid.NewGuid();
            context.Claims.Add(new Claim { Id = claimId, OrganisationId = organisationContext.OrganisationId });
            context.ReserveHistoryEntries.Add(new ReserveHistory
            {
                Id = historyId,
                ReserveTransactionId = reserveId,
                ClaimId = claimId,
                ReserveComponentId = componentId,
                ChangeSequence = 2,
                Amount = 12_345.67m,
                Status = "Approved",
                IdempotencyKey = TestIdempotencyKey
            });
            context.ReservePostingProjections.Add(new ReservePostingProjection
            {
                Id = Guid.NewGuid(), ReserveHistoryId = historyId, PostingStatus = "Pending",
                PostedAmount = 12_345.67m
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            var handler = new EfReservePostingJobHandler(
                context, new EfAuditLogService(context), TimeProvider.System, organisationContext);
            return new Fixture(context, organisationContext, handler, claimId, reserveId, historyId);
        }

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private sealed class MutableOrganisationContext(Guid organisationId)
        : IOrganisationContext, IBackgroundOrganisationContext
    {
        public Guid OrganisationId { get; private set; } = organisationId;
        public void SetOrganisationId(Guid value) => OrganisationId = value;
        public void Clear() => OrganisationId = Guid.Empty;
    }
}
