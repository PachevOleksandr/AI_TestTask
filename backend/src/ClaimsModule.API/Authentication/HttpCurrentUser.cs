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

public sealed class HttpOrganisationContext(IHttpContextAccessor accessor) : IOrganisationContext
{
    public Guid OrganisationId => Guid.TryParse(
        accessor.HttpContext?.User.FindFirstValue(JwtClaimNames.OrganisationId), out var organisationId)
        ? organisationId
        : throw new InvalidOperationException("The authenticated principal has no valid organisation ID.");
}
