using System.Security.Claims;
using ClaimsModule.Application.Abstractions;

namespace ClaimsModule.API.Authentication;

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal Principal => accessor.HttpContext?.User
        ?? throw new InvalidOperationException("No authenticated HTTP context is available.");

    public Guid UserId => Guid.TryParse(Principal.FindFirstValue(JwtClaimNames.UserId), out var userId)
        ? userId
        : throw new InvalidOperationException("The authenticated principal has no valid user ID.");

    public string Role => Principal.FindFirstValue(JwtClaimNames.Role)
        ?? throw new InvalidOperationException("The authenticated principal has no role.");
}

public sealed class HttpOrganisationContext(
    IHttpContextAccessor accessor,
    IBackgroundOrganisationContext backgroundOrganisationContext) : IOrganisationContext
{
    public Guid OrganisationId
    {
        get
        {
            var principal = accessor.HttpContext?.User;
            var claimValue = principal?.FindFirstValue(JwtClaimNames.OrganisationId);
            if (Guid.TryParse(claimValue, out var organisationId))
            {
                return organisationId;
            }

            if (principal?.Identity?.IsAuthenticated == true)
            {
                throw new InvalidOperationException("The authenticated principal has no valid organisation ID.");
            }

            if (backgroundOrganisationContext.OrganisationId != Guid.Empty)
            {
                return backgroundOrganisationContext.OrganisationId;
            }

            throw new InvalidOperationException("No organisation ID is available for this operation.");
        }
    }
}

public sealed class BackgroundOrganisationContext : IBackgroundOrganisationContext
{
    public Guid OrganisationId { get; private set; }

    public void SetOrganisationId(Guid organisationId)
    {
        if (organisationId == Guid.Empty)
        {
            throw new ArgumentException("Organisation ID must be provided.", nameof(organisationId));
        }

        OrganisationId = organisationId;
    }

    public void Clear() => OrganisationId = Guid.Empty;
}
