using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClaimsModule.Tests.Persistence;

public sealed class ClaimPartyStoreTests
{
    [Fact]
    public async Task Removing_last_claimant_is_rejected_without_soft_delete_or_audit()
    {
        await using var fixture = await Fixture.CreateAsync(claimantCount: 1);
        var store = new EfClaimPartyStore(fixture.Context, new EfAuditLogService(fixture.Context));

        var error = await Assert.ThrowsAsync<FluentValidation.ValidationException>(() => store.RemoveAsync(
            fixture.ClaimId, fixture.PartyIds[0], Guid.NewGuid(), TestContext.Current.CancellationToken));

        Assert.Contains(error.Errors, failure => failure.PropertyName == "partyId");
        Assert.False((await fixture.Context.ClaimParties.SingleAsync(TestContext.Current.CancellationToken)).IsDeleted);
        Assert.Empty(await fixture.Context.ClaimAuditLogs.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Removing_one_of_multiple_claimants_soft_deletes_party_and_writes_audit()
    {
        await using var fixture = await Fixture.CreateAsync(claimantCount: 2);
        var actorId = Guid.NewGuid();
        var store = new EfClaimPartyStore(fixture.Context, new EfAuditLogService(fixture.Context));

        await store.RemoveAsync(fixture.ClaimId, fixture.PartyIds[0], actorId, TestContext.Current.CancellationToken);

        Assert.True(await fixture.Context.ClaimParties.IgnoreQueryFilters()
            .AnyAsync(value => value.Id == fixture.PartyIds[0] && value.IsDeleted, TestContext.Current.CancellationToken));
        var audit = Assert.Single(await fixture.Context.ClaimAuditLogs.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal("PARTY_REMOVED", audit.EventType);
        Assert.Equal(actorId, audit.TriggeredBy);
        Assert.Equal(fixture.PartyIds[0], audit.RelatedEntityId);
    }

    [Fact]
    public async Task Adding_party_persists_party_and_audit_in_same_unit_of_work()
    {
        await using var fixture = await Fixture.CreateAsync(claimantCount: 0);
        var actorId = Guid.NewGuid();
        var store = new EfClaimPartyStore(fixture.Context, new EfAuditLogService(fixture.Context));

        var result = await store.AddAsync(fixture.ClaimId,
            new CreateClaimParty("Claimant", "Person", "Alex", "Example", null, null, null), actorId,
            TestContext.Current.CancellationToken);

        Assert.Equal("Alex", result.FirstName);
        var audit = Assert.Single(await fixture.Context.ClaimAuditLogs.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal("PARTY_ADDED", audit.EventType);
        Assert.Equal(actorId, audit.TriggeredBy);
        Assert.Equal(result.Id, audit.RelatedEntityId);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private Fixture(ClaimsDbContext context, Guid claimId, IReadOnlyList<Guid> partyIds)
        {
            Context = context;
            ClaimId = claimId;
            PartyIds = partyIds;
        }

        public ClaimsDbContext Context { get; }
        public Guid ClaimId { get; }
        public IReadOnlyList<Guid> PartyIds { get; }

        public static async Task<Fixture> CreateAsync(int claimantCount)
        {
            var organisationId = Guid.NewGuid();
            var options = new DbContextOptionsBuilder<ClaimsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            var context = new ClaimsDbContext(options, new TestOrganisationContext(organisationId));
            var claimId = Guid.NewGuid();
            var partyIds = Enumerable.Range(0, claimantCount).Select(_ => Guid.NewGuid()).ToArray();
            context.Claims.Add(new Claim { Id = claimId, OrganisationId = organisationId, ClaimNumber = "CLM-TEST" });
            foreach (var id in partyIds)
            {
                context.ClaimParties.Add(new ClaimParty
                {
                    Id = id,
                    OrganisationId = organisationId,
                    ClaimId = claimId,
                    Role = "Claimant",
                    PartyType = "Person",
                    FirstName = "Example",
                    LastName = "Claimant"
                });
            }
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            return new Fixture(context, claimId, partyIds);
        }

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private sealed class TestOrganisationContext(Guid organisationId) : IOrganisationContext
    {
        public Guid OrganisationId => organisationId;
    }
}
