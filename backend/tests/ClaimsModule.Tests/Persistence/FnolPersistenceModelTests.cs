using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policy;
using ClaimsModule.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClaimsModule.Tests.Persistence;

public sealed class FnolPersistenceModelTests
{
    [Fact]
    public void Loss_event_does_not_require_a_known_cause_code_row()
    {
        var options = new DbContextOptionsBuilder<ClaimsDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        using var context = new ClaimsDbContext(options, new TestOrganisationContext());

        var causeCodeForeignKey = context.Model.FindEntityType(typeof(LossEvent))!
            .GetForeignKeys()
            .SingleOrDefault(key => key.PrincipalEntityType.ClrType == typeof(CauseOfLossCode));

        Assert.Null(causeCodeForeignKey);
    }

    private sealed class TestOrganisationContext : IOrganisationContext
    {
        public Guid OrganisationId => Guid.NewGuid();
    }
}
