using System.Text;
using ClaimsModule.Application.Abstractions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace ClaimsModule.API.Authentication;

public static class AuthenticationRegistration
{
    public static IServiceCollection AddClaimsModuleAuthentication(this IServiceCollection services, string signingKey)
    {
        _ = new MockBearerTokenIssuer(signingKey);

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<IBackgroundOrganisationContext, BackgroundOrganisationContext>();
        services.AddScoped<IOrganisationContext, HttpOrganisationContext>();
        services.AddSingleton(new MockBearerTokenIssuer(signingKey));
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = MockBearerTokenIssuer.Issuer,
                    ValidateAudience = true,
                    ValidAudience = MockBearerTokenIssuer.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = JwtClaimNames.UserId,
                    RoleClaimType = JwtClaimNames.Role
                };
            });
        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
            options.AddPolicy("Handler", policy => policy.RequireRole(
                ClaimRoles.Handler, ClaimRoles.Supervisor, ClaimRoles.Manager));
            options.AddPolicy("Supervisor", policy => policy.RequireRole(
                ClaimRoles.Supervisor, ClaimRoles.Manager));
            options.AddPolicy("Manager", policy => policy.RequireRole(ClaimRoles.Manager));
        });

        return services;
    }
}
