using ClaimsModule.Domain.Claims;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Persistence.Configurations;
using ClaimsModule.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClaimsModule.Tests.Persistence;

public sealed class SlaMonitoringJobHandlerTests
{
    [Fact]
    public async Task Scan_audits_stale_draft_and_open_claims_without_changing_status()
    {
        await using var fixture = await Fixture.CreateAsync();
        var staleClaim = await fixture.Context.Claims.IgnoreQueryFilters().SingleAsync(
            value => value.Id == fixture.DraftClaimId, TestContext.Current.CancellationToken);
        Assert.True((staleClaim.UpdatedAt ?? staleClaim.CreatedAt) <= fixture.Clock.GetUtcNow().AddHours(-48));
        var handler = fixture.CreateHandler();

        await handler.ScanAsync(TestContext.Current.CancellationToken);

        var events = await fixture.Context.ClaimAuditLogs.IgnoreQueryFilters()
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, events.Count);
        Assert.All(events, audit => Assert.Equal("SLA_BREACH_DETECTED", audit.EventType));
        Assert.All(events, audit => Assert.Contains("48 hours", audit.Description));
        Assert.Equal("Draft", (await fixture.Context.Claims.IgnoreQueryFilters().SingleAsync(value => value.Id == fixture.DraftClaimId,
            TestContext.Current.CancellationToken)).Status);
        Assert.Equal("Open", (await fixture.Context.Claims.IgnoreQueryFilters().SingleAsync(value => value.Id == fixture.OpenClaimId,
            TestContext.Current.CancellationToken)).Status);
        Assert.Equal(2, await fixture.Context.ClaimSlaBreachStates.IgnoreQueryFilters()
            .CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Rolling_window_suppresses_events_until_24_hours_after_last_breach()
    {
        await using var fixture = await Fixture.CreateAsync();
        var handler = fixture.CreateHandler();
        await handler.ScanAsync(TestContext.Current.CancellationToken);
        fixture.Clock.Advance(TimeSpan.FromHours(23));

        await handler.ScanAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, await fixture.Context.ClaimAuditLogs.IgnoreQueryFilters()
            .CountAsync(TestContext.Current.CancellationToken));
        fixture.Clock.Advance(TimeSpan.FromHours(2));

        await handler.ScanAsync(TestContext.Current.CancellationToken);

        Assert.Equal(4, await fixture.Context.ClaimAuditLogs.IgnoreQueryFilters()
            .CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Scan_ignores_fresh_and_closed_claims()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.AddClaim("Draft", fixture.Clock.GetUtcNow().AddHours(-47), Guid.NewGuid());
        fixture.AddClaim("Closed", fixture.Clock.GetUtcNow().AddHours(-90), Guid.NewGuid());
        await fixture.Context.SaveChangesAsync(TestContext.Current.CancellationToken);

        await fixture.CreateHandler().ScanAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, await fixture.Context.ClaimAuditLogs.IgnoreQueryFilters()
            .CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Scan_sets_tenant_context_when_processing_claims_from_multiple_organisations()
    {
        await using var fixture = await Fixture.CreateAsync();
        var otherOrganisationId = Guid.NewGuid();
        var otherClaimId = Guid.NewGuid();
        fixture.OrganisationContext.SetOrganisationId(otherOrganisationId);
        fixture.AddClaim("Open", fixture.Clock.GetUtcNow().AddHours(-55), otherClaimId);
        await fixture.Context.SaveChangesAsync(TestContext.Current.CancellationToken);
        fixture.OrganisationContext.SetOrganisationId(fixture.OrganisationId);

        await fixture.CreateHandler().ScanAsync(TestContext.Current.CancellationToken);

        var events = await fixture.Context.ClaimAuditLogs.IgnoreQueryFilters()
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(3, events.Count);
        Assert.Contains(events, value => value.ClaimId == otherClaimId &&
            value.OrganisationId == otherOrganisationId && value.EventType == "SLA_BREACH_DETECTED");
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private Fixture(ClaimsDbContext context, MutableClock clock, MutableOrganisationContext organisationContext,
            Guid draftClaimId, Guid openClaimId)
        {
            Context = context;
            Clock = clock;
            OrganisationContext = organisationContext;
            DraftClaimId = draftClaimId;
            OpenClaimId = openClaimId;
        }

        public ClaimsDbContext Context { get; }
        public MutableClock Clock { get; }
        public MutableOrganisationContext OrganisationContext { get; }
        public Guid DraftClaimId { get; }
        public Guid OpenClaimId { get; }
        public Guid OrganisationId => ReferenceSeedData.OrganisationId;

        public static async Task<Fixture> CreateAsync()
        {
            var clock = new MutableClock(DateTimeOffset.Parse("2026-12-07T10:00:00Z"));
            var organisationContext = new MutableOrganisationContext(ReferenceSeedData.OrganisationId);
            var options = new DbContextOptionsBuilder<ClaimsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            var context = new ClaimsDbContext(options, organisationContext, timeProvider: clock);
            var draftId = Guid.NewGuid();
            var openId = Guid.NewGuid();
            AddClaim(context, "Draft", clock.GetUtcNow().AddHours(-48), draftId);
            AddClaim(context, "Open", clock.GetUtcNow().AddHours(-60), openId);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            return new Fixture(context, clock, organisationContext, draftId, openId);
        }

        public void AddClaim(string status, DateTimeOffset updatedAt, Guid id) => AddClaim(Context, status, updatedAt, id);

        public SlaMonitoringJobHandler CreateHandler() => new(Context, new EfAuditLogService(Context),
            Clock, OrganisationContext);

        public ValueTask DisposeAsync() => Context.DisposeAsync();

        private static void AddClaim(ClaimsDbContext context, string status, DateTimeOffset updatedAt, Guid id) =>
            context.Claims.Add(new Claim
            {
                Id = id,
                ClaimNumber = $"CLM-SLA-{id:N}",
                Status = status,
                UpdatedAt = updatedAt
            });
    }

    private sealed class MutableClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class MutableOrganisationContext(Guid organisationId)
        : IOrganisationContext, IBackgroundOrganisationContext
    {
        public Guid OrganisationId { get; private set; } = organisationId;
        public void SetOrganisationId(Guid value) => OrganisationId = value;
        public void Clear() => OrganisationId = Guid.Empty;
    }
}
