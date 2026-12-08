using System.Security.Cryptography;
using ClaimsModule.API.Authentication;
using ClaimsModule.API.Errors;
using ClaimsModule.Application;
using ClaimsModule.Persistence;
using ClaimsModule.Persistence.Configurations;
using ClaimsModule.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Hangfire;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddBackendLocalSettings();
var configuredUrls = builder.Configuration["Api:Urls"];
if (!string.IsNullOrWhiteSpace(configuredUrls))
{
    builder.WebHost.UseUrls(configuredUrls);
}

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
builder.Services.AddScoped<ClaimsModule.Application.Abstractions.ICorrelationContext, HttpCorrelationContext>();
builder.Services.AddScoped<HttpIdempotencyContext>();
builder.Services.AddScoped<ClaimsModule.Application.Abstractions.IRequestIdempotencyContext>(services =>
    services.GetRequiredService<HttpIdempotencyContext>());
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
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.Configure<ApiBehaviorOptions>(options =>
    options.InvalidModelStateResponseFactory = ApiProblemDetailsFactory.CreateModelStateResponse);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddApplication(builder.Configuration["AutoMapper:LicenseKey"]);
builder.Services.AddPersistence(connectionString);
builder.Services.AddDocumentStorage(builder.Configuration);
builder.Services.AddReservePostingHangfire(connectionString);
builder.Services.AddHealthChecks()
    .AddDbContextCheck<ClaimsDbContext>(name: "sql-server", failureStatus: HealthStatus.Unhealthy);

var app = builder.Build();

app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<SlaMonitoringJob>(
    SlaMonitoringJob.RecurringJobId,
    job => job.ExecuteAsync(CancellationToken.None),
    "*/15 * * * *",
    new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<IdempotencyRequestMiddleware>();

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
