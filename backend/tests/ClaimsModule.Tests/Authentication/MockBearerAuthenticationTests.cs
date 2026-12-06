using System.Net;
using System.Net.Http.Headers;
using ClaimsModule.API.Authentication;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Persistence.Configurations;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ClaimsModule.Tests.Authentication;

public sealed class MockBearerAuthenticationTests
{
    private const string SigningKey = "test-signing-key-that-is-at-least-thirty-two-bytes";

    [Fact]
    public async Task Protected_endpoint_returns_unauthorized_without_bearer_token()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();

        var response = await client.GetAsync("/identity", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Authenticated_role_can_read_identity_but_cannot_access_manager_endpoint()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var tokenIssuer = new MockBearerTokenIssuer(SigningKey);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", tokenIssuer.CreateToken("handler"));

        var identityResponse = await client.GetAsync("/identity", TestContext.Current.CancellationToken);
        var supervisorResponse = await client.GetAsync("/supervisor", TestContext.Current.CancellationToken);
        var managerResponse = await client.GetAsync("/manager", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, identityResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, supervisorResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, managerResponse.StatusCode);
        var body = await identityResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains(MockBearerTokenIssuer.GetUserId("handler").ToString(), body);
        Assert.Contains("\"role\":\"handler\"", body);
        Assert.Contains(ReferenceSeedData.OrganisationId.ToString(), body);
    }

    [Fact]
    public async Task Manager_role_can_access_manager_endpoint()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var tokenIssuer = new MockBearerTokenIssuer(SigningKey);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", tokenIssuer.CreateToken("manager"));

        var response = await client.GetAsync("/manager", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("supervisor", "/supervisor")]
    [InlineData("manager", "/supervisor")]
    public async Task Supervisor_and_manager_roles_can_access_supervisor_endpoint(string role, string path)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var tokenIssuer = new MockBearerTokenIssuer(SigningKey);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenIssuer.CreateToken(role));

        var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Tampered_token_is_unauthorized()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var tokenIssuer = new MockBearerTokenIssuer(SigningKey);
        var token = tokenIssuer.CreateToken("supervisor");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token + "tampered");

        var response = await client.GetAsync("/identity", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static TestServer CreateServer()
    {
        return new TestServer(new WebHostBuilder()
            .ConfigureServices(services =>
            {
                services.AddRouting();
                services.AddClaimsModuleAuthentication(SigningKey);
            })
            .Configure(app =>
            {
                app.UseRouting();
                app.UseAuthentication();
                app.UseAuthorization();
                app.UseEndpoints(endpoints =>
                {
                    endpoints.MapGet("/identity", (ICurrentUser user, IOrganisationContext organisation) =>
                        Results.Json(new { userId = user.UserId, role = user.Role, organisationId = organisation.OrganisationId }));
                    endpoints.MapGet("/manager", () => Results.Ok())
                        .RequireAuthorization("Manager");
                    endpoints.MapGet("/supervisor", () => Results.Ok())
                        .RequireAuthorization("Supervisor");
                });
            }));
    }
}
