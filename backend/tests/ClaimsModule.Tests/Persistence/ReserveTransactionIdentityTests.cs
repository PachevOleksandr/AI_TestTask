using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClaimsModule.Tests.Persistence;

public sealed class ReserveTransactionIdentityTests
{
    [Fact]
    public void Reserve_history_maps_stable_transaction_identity_for_immutable_events()
    {
        var options = new DbContextOptionsBuilder<ClaimsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        using var context = new ClaimsDbContext(options, new TestOrganisationContext());
        var entity = context.Model.FindEntityType(typeof(ReserveHistory))!;

        var property = entity.FindProperty("ReserveTransactionId");
        Assert.NotNull(property);
        Assert.Equal(typeof(Guid), property.ClrType);
        Assert.False(property.IsNullable);
        Assert.Contains(entity.GetIndexes(), index => index.Properties.Select(value => value.Name)
            .SequenceEqual(["OrganisationId", "ReserveTransactionId", "ChangeSequence"]));
    }

    private sealed class TestOrganisationContext : IOrganisationContext
    {
        public Guid OrganisationId => Guid.NewGuid();
    }
}
