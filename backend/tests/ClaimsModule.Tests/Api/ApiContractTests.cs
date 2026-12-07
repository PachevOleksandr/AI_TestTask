using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClaimsModule.API.Authentication;
using ClaimsModule.API.Errors;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ClaimsModule.Tests.Api;

public sealed class ApiContractTests
{
    [Fact]
    public async Task Correlation_id_is_returned_and_available_to_application_services()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var expectedId = Guid.NewGuid();
        client.DefaultRequestHeaders.Add(CorrelationIdMiddleware.HeaderName, expectedId.ToString());

        var response = await client.GetAsync("/correlation", TestContext.Current.CancellationToken);
        using var body = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(expectedId.ToString(), response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single());
        Assert.Equal(expectedId, body.RootElement.GetProperty("correlationId").GetGuid());
    }

    [Fact]
    public async Task Missing_correlation_id_is_generated_and_returned()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();

        var response = await client.GetAsync("/correlation", TestContext.Current.CancellationToken);
        using var body = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);

        var responseId = Guid.Parse(response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single());
        Assert.Equal(responseId, body.RootElement.GetProperty("correlationId").GetGuid());
    }

    [Fact]
    public async Task Fluent_validation_errors_use_422_problem_details_with_field_keys()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var response = await client.GetAsync("/validation-exception", TestContext.Current.CancellationToken);
        using var body = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(response.StatusCode == HttpStatusCode.UnprocessableEntity,
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(422, body.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("urn:claims-module:problem:validation", body.RootElement.GetProperty("type").GetString());
        Assert.Equal("VALIDATION_FAILED", body.RootElement.GetProperty("code").GetString());
        Assert.Contains("Loss date must be valid.", body.RootElement.GetProperty("errors").GetProperty("lossDate").EnumerateArray().Select(error => error.GetString()));
        Assert.True(body.RootElement.TryGetProperty("traceId", out _));
        Assert.True(body.RootElement.TryGetProperty("correlationId", out _));
    }

    [Fact]
    public async Task Workflow_validation_exposes_valid_statuses_and_blockers()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var response = await client.GetAsync("/workflow-validation", TestContext.Current.CancellationToken);
        using var body = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("Open", body.RootElement.GetProperty("validNextStatuses")[0].GetString());
        Assert.Equal("CLAIMANT_REQUIRED", body.RootElement.GetProperty("blockers")[0].GetString());
    }

    [Fact]
    public async Task Reserve_validation_exposes_aggregate_warning()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var response = await client.GetAsync("/reserve-validation", TestContext.Current.CancellationToken);
        using var body = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("MANAGER_OVERRIDE_REQUIRED", body.RootElement.GetProperty("blockers")[0].GetString());
        Assert.Contains("$10,000,000", body.RootElement.GetProperty("warnings")[0].GetString());
    }

    [Fact]
    public async Task Model_validation_errors_use_422_problem_details()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var response = await client.PostAsJsonAsync(
            "/test-validation",
            new ValidationProbeRequest { LossDate = string.Empty },
            TestContext.Current.CancellationToken);
        using var body = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(response.StatusCode == HttpStatusCode.UnprocessableEntity,
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("VALIDATION_FAILED", body.RootElement.GetProperty("code").GetString());
        Assert.Contains("lossDate", body.RootElement.GetProperty("errors").EnumerateObject().Select(error => error.Name));
    }

    [Fact]
    public async Task Malformed_json_uses_400_problem_details()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        using var content = new StringContent("{ malformed", Encoding.UTF8, "application/json");
        var response = await client.PostAsync("/test-validation", content, TestContext.Current.CancellationToken);
        using var body = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(response.StatusCode == HttpStatusCode.BadRequest,
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("BAD_REQUEST", body.RootElement.GetProperty("code").GetString());
        Assert.True(body.RootElement.TryGetProperty("errors", out _));

        using var missingBody = new StringContent(string.Empty, Encoding.UTF8, "application/json");
        var emptyResponse = await client.PostAsync("/test-validation", missingBody, TestContext.Current.CancellationToken);
        using var emptyProblem = await JsonDocument.ParseAsync(
            await emptyResponse.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, emptyResponse.StatusCode);
        Assert.Equal("BAD_REQUEST", emptyProblem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Internal_exception_details_are_not_returned_to_the_client()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();

        var response = await client.GetAsync("/internal-error", TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("sensitive database detail", body);
        Assert.Contains("INTERNAL_ERROR", body);
        Assert.Contains("traceId", body);
    }

    [Fact]
    public async Task Idempotency_conflict_uses_409_problem_details()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();

        var response = await client.GetAsync("/idempotency-conflict", TestContext.Current.CancellationToken);
        using var body = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("IDEMPOTENCY_CONFLICT", body.RootElement.GetProperty("code").GetString());
        Assert.Equal("urn:claims-module:problem:conflict", body.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Idempotency_request_metadata_contains_key_and_hashes_body_and_route()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        client.DefaultRequestHeaders.Add(IdempotencyRequestMiddleware.HeaderName, "request-123");

        var response = await client.PostAsJsonAsync(
            "/idempotency-context?source=fnol",
            new { lossDate = "2026-01-01" },
            TestContext.Current.CancellationToken);
        var request = await response.Content.ReadFromJsonAsync<IdempotencyRequest>(
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("request-123", request?.Key);
        Assert.NotEqual(request?.ScopeHash, request?.RequestHash);
        Assert.Equal(64, request?.ScopeHash.Length);
        Assert.Equal(64, request?.RequestHash.Length);

        var otherRouteScopeResponse = await client.PostAsJsonAsync(
            "/idempotency-context?source=other",
            new { lossDate = "2026-01-01" },
            TestContext.Current.CancellationToken);
        var otherScope = await otherRouteScopeResponse.Content.ReadFromJsonAsync<IdempotencyRequest>(
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotEqual(request?.ScopeHash, otherScope?.ScopeHash);
        Assert.Equal(request?.RequestHash, otherScope?.RequestHash);
    }

    [Fact]
    public async Task Idempotency_hashing_preserves_body_for_model_binding()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        client.DefaultRequestHeaders.Add(IdempotencyRequestMiddleware.HeaderName, "request-123");

        var response = await client.PostAsJsonAsync(
            "/test-validation",
            new ValidationProbeRequest { LossDate = "2026-01-01" },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_idempotency_key_returns_structured_400()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        client.DefaultRequestHeaders.Add(IdempotencyRequestMiddleware.HeaderName, new string('a', 256));

        var response = await client.PostAsync(
            "/idempotency-context",
            new StringContent("{}", Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var body = JsonDocument.Parse(responseBody);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("BAD_REQUEST", body.RootElement.GetProperty("code").GetString());
        Assert.True(body.RootElement.TryGetProperty("correlationId", out _));
    }

    private static TestServer CreateServer() => new(new WebHostBuilder()
        .ConfigureServices(services =>
        {
            services.AddProblemDetails();
            services.AddExceptionHandler<GlobalExceptionHandler>();
            services.AddHttpContextAccessor();
            services.AddScoped<ICorrelationContext, HttpCorrelationContext>();
            services.AddScoped<HttpIdempotencyContext>();
            services.AddScoped<IRequestIdempotencyContext>(provider => provider.GetRequiredService<HttpIdempotencyContext>());
            services.AddRouting();
            services.AddControllers()
                .AddApplicationPart(typeof(ValidationProbeController).Assembly);
            services.Configure<ApiBehaviorOptions>(options =>
                options.InvalidModelStateResponseFactory = ApiProblemDetailsFactory.CreateModelStateResponse);
        })
        .Configure(app =>
        {
            app.UseMiddleware<CorrelationIdMiddleware>();
            app.UseExceptionHandler();
            app.UseRouting();
            app.UseMiddleware<IdempotencyRequestMiddleware>();
            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
                endpoints.MapGet("/correlation", (ICorrelationContext correlation) =>
                    Results.Json(new { correlationId = correlation.CorrelationId }));
                endpoints.MapGet("/validation-exception", (HttpContext _) => Task.FromException(
                    new ValidationException([new ValidationFailure("lossDate", "Loss date must be valid.")])))
                    .AllowAnonymous();
                endpoints.MapGet("/workflow-validation", (HttpContext _) => Task.FromException(
                    new ClaimWorkflowValidationException(
                        [new ValidationFailure("blockers", "CLAIMANT_REQUIRED")],
                        ["Open"],
                        ["CLAIMANT_REQUIRED"])))
                    .AllowAnonymous();
                endpoints.MapGet("/reserve-validation", (HttpContext _) => Task.FromException(
                    new ReserveWorkflowValidationException(
                        [new ValidationFailure("amount", "Manager override required.")],
                        ["MANAGER_OVERRIDE_REQUIRED"],
                        ["The projected approved reserve total exceeds $10,000,000."])))
                    .AllowAnonymous();
                endpoints.MapGet("/internal-error", (HttpContext _) => Task.FromException(
                    new InvalidOperationException("sensitive database detail")));
                endpoints.MapGet("/idempotency-conflict", (HttpContext _) => Task.FromException(
                    new IdempotencyConflictException()));
                endpoints.MapPost("/idempotency-context", (IRequestIdempotencyContext request) =>
                    Results.Json(request.Request));
            });
        }));
}

[ApiController]
[Route("test-validation")]
public sealed class ValidationProbeController : ControllerBase
{
    [HttpPost]
    public IActionResult Validate([FromBody] ValidationProbeRequest request) => Ok();
}

public sealed class ValidationProbeRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    public string? LossDate { get; set; }
}
