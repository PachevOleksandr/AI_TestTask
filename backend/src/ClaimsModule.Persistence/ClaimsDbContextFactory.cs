using ClaimsModule.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ClaimsModule.Persistence;

public sealed class ClaimsDbContextFactory : IDesignTimeDbContextFactory<ClaimsDbContext>
{
    public ClaimsDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddBackendLocalSettings()
            .Build();
        var connectionString = configuration.GetConnectionString("ClaimsDatabase");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "SQL Server connection is not configured. Add ConnectionStrings:ClaimsDatabase to backend/local.settings.json or set ConnectionStrings__ClaimsDatabase.");
        }

        var options = new DbContextOptionsBuilder<ClaimsDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new ClaimsDbContext(options, new DesignTimeOrganisationContext());
    }

    private sealed class DesignTimeOrganisationContext : IOrganisationContext
    {
        public Guid OrganisationId => Configurations.ReferenceSeedData.OrganisationId;
    }
}
