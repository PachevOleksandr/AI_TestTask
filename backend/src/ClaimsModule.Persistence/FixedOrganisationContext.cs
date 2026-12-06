using ClaimsModule.Application.Abstractions;
using ClaimsModule.Persistence.Configurations;

namespace ClaimsModule.Persistence;

public sealed class FixedOrganisationContext : IOrganisationContext
{
    public Guid OrganisationId => ReferenceSeedData.OrganisationId;
}
