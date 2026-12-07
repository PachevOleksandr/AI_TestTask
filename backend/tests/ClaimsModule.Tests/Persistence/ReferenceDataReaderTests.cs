using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policy;
using ClaimsModule.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClaimsModule.Tests.Persistence;

public sealed class ReferenceDataReaderTests
{
    [Fact]
    public async Task Reference_search_is_tenant_scoped_and_coverage_includes_policy_coverages()
    {
        var organisationId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<ClaimsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new ClaimsDbContext(options, new TestOrganisationContext(organisationId));
        var policy = new Policy
        {
            Id = Guid.NewGuid(), OrganisationId = organisationId, PolicyNumber = "POL-100",
            ClientName = "Example Client", EffectiveDate = new DateOnly(2026, 1, 1),
            ExpirationDate = new DateOnly(2026, 12, 31), Status = "Active"
        };
        context.Policies.Add(policy);
        context.PolicyCoverages.Add(new PolicyCoverage
        {
            Id = Guid.NewGuid(), OrganisationId = organisationId, PolicyId = policy.Id, CoverageType = "Vehicle"
        });
        context.CauseOfLossCodes.AddRange(
            new CauseOfLossCode { Id = Guid.NewGuid(), OrganisationId = organisationId, Code = "COL-A", Name = "Active", PerilCategory = "Auto", IsActive = true },
            new CauseOfLossCode { Id = Guid.NewGuid(), OrganisationId = organisationId, Code = "COL-I", Name = "Inactive", PerilCategory = "Auto", IsActive = false });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        context.ChangeTracker.Clear();
        await using (var otherTenantContext = new ClaimsDbContext(options, new TestOrganisationContext(Guid.NewGuid())))
        {
            otherTenantContext.CauseOfLossCodes.Add(new CauseOfLossCode
            {
                Id = Guid.NewGuid(), Code = "COL-X", Name = "Other tenant", PerilCategory = "Auto", IsActive = true
            });
            await otherTenantContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var reader = new EfReferenceDataReader(context);
        var activeCauses = await reader.ListActiveCausesAsync(TestContext.Current.CancellationToken);
        var inactiveCause = await reader.FindCauseAsync("COL-I", TestContext.Current.CancellationToken);
        var policies = await reader.SearchPoliciesAsync("Example", TestContext.Current.CancellationToken);
        var coverages = await reader.GetPolicyWithCoveragesAsync(policy.Id, TestContext.Current.CancellationToken);

        Assert.Single(activeCauses);
        Assert.NotNull(inactiveCause);
        Assert.Single(policies);
        Assert.Single(coverages!.Coverages);
    }

    private sealed class TestOrganisationContext(Guid organisationId) : IOrganisationContext
    {
        public Guid OrganisationId => organisationId;
    }
}
