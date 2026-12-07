namespace ClaimsModule.Application.Abstractions;

public interface IBackgroundOrganisationContext : IOrganisationContext
{
    void SetOrganisationId(Guid organisationId);
    void Clear();
}
