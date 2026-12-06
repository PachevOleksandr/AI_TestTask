using System.Security.Cryptography;
using ClaimsModule.API.Authentication;
using ClaimsModule.API.Errors;
using ClaimsModule.Application;
using ClaimsModule.Persistence;
using ClaimsModule.Persistence.Configurations;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddBackendLocalSettings();

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.TimestampFormat = "O";
});

var connectionString = builder.Configuration.GetConnectionString("ClaimsDatabase");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "SQL Server connection is not configured. Add ConnectionStrings:ClaimsDatabase to backend/local.settings.json, use user secrets, or set ConnectionStrings__ClaimsDatabase.");
}

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
var signingKey = builder.Configuration["Authentication:SigningKey"];
if (string.IsNullOrWhiteSpace(signingKey))
{
    if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "Authentication:SigningKey must be configured outside Development using user secrets or Authentication__SigningKey.");
    }

    signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
}
builder.Services.AddClaimsModuleAuthentication(signingKey);
builder.Services.AddControllers();
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(item => item.Value?.Errors.Count > 0)
            .ToDictionary(
                item => item.Key,
                item => item.Value!.Errors
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? "The supplied value is invalid."
                        : error.ErrorMessage)
                    .ToArray());

        var problem = new ValidationProblemDetails(errors)
        {
            Type = "urn:claims-module:problem:validation",
            Title = "One or more validation errors occurred.",
            Status = StatusCodes.Status422UnprocessableEntity,
            Instance = context.HttpContext.Request.Path
        };
        problem.Extensions["code"] = "VALIDATION_FAILED";
        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;

        return new UnprocessableEntityObjectResult(problem);
    };
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddApplication(builder.Configuration["AutoMapper:LicenseKey"]);
builder.Services.AddPersistence(connectionString);
builder.Services.AddHealthChecks()
    .AddDbContextCheck<ClaimsDbContext>(name: "sql-server", failureStatus: HealthStatus.Unhealthy);

var app = builder.Build();

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
}).AllowAnonymous();
app.MapHealthChecks("/health/ready").AllowAnonymous();

if (app.Environment.IsDevelopment())
{
    var testing = app.MapGroup("/api/testing");
    testing.MapPost("/mock-token", (MockTokenRequest request, MockBearerTokenIssuer issuer) =>
    {
        if (request.Role is null || !ClaimRoles.IsSupported(request.Role))
        {
            return Results.BadRequest(new { error = "Role must be handler, supervisor, or manager." });
        }

        return Results.Ok(new
        {
            accessToken = issuer.CreateToken(request.Role),
            tokenType = "Bearer",
            expiresInSeconds = 900,
            userId = MockBearerTokenIssuer.GetUserId(request.Role),
            organisationId = ReferenceSeedData.OrganisationId,
            role = request.Role
        });
    }).AllowAnonymous();

    testing.MapGet("/identity", (ClaimsModule.Application.Abstractions.ICurrentUser user,
        ClaimsModule.Application.Abstractions.IOrganisationContext organisation) =>
        Results.Ok(new { userId = user.UserId, role = user.Role, organisationId = organisation.OrganisationId }))
        .RequireAuthorization();
    testing.MapGet("/roles/handler", () => Results.Ok(new { allowed = true }))
        .RequireAuthorization("Handler");
    testing.MapGet("/roles/supervisor", () => Results.Ok(new { allowed = true }))
        .RequireAuthorization("Supervisor");
    testing.MapGet("/roles/manager", () => Results.Ok(new { allowed = true }))
        .RequireAuthorization("Manager");
}

app.Run();

internal sealed record MockTokenRequest(string? Role);
