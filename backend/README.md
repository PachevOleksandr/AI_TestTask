# Claims Management System

Backend foundation for the assessment-defined Claims Management System. The current backend scaffold provides the Clean Architecture solution, SQL Server persistence model, seeded reference data, MediatR validation pipeline, API error handling, JSON console logs, Swagger, and health endpoints. Claim workflow handlers and frontend features are separate implementation work.

## Prerequisites

- .NET 9 SDK
- SQL Server 2022 or Azure SQL

Run backend commands from `backend/`. If your shell starts at the repository root, use `Set-Location backend` first.

## Configure SQL Server

Do not commit connection strings or credentials. Local API startup and EF migration commands load `backend/local.settings.json` when it is present; that file is gitignored. Alternatively, configure `ConnectionStrings:ClaimsDatabase` through .NET user secrets or the `ConnectionStrings__ClaimsDatabase` environment variable. Environment variables override the local settings file.

For a development API run without the local settings file, set the secret with:

```powershell
dotnet user-secrets set "ConnectionStrings:ClaimsDatabase" "<your SQL Server connection string>" --project src/ClaimsModule.API
```

Set an AutoMapper key separately as `AutoMapper:LicenseKey` through user secrets or `AutoMapper__LicenseKey` in the environment. AutoMapper 15.1.4 is used because earlier versions are affected by published high-severity recursion/denial-of-service advisories; a valid license key is required by AutoMapper 15. Do not commit the key.

## Restore, migrate, and run

From the repository root, enter `backend/` first. Run the remaining commands there so `global.json` selects the required .NET 9 SDK and the local tool manifest is discovered:

```powershell
Set-Location backend
dotnet restore ClaimsModule.sln
dotnet tool restore
dotnet tool run dotnet-ef migrations list --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.Persistence
dotnet tool run dotnet-ef database update --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.Persistence
dotnet run --project src/ClaimsModule.API
```

In PowerShell, the environment variable is process-scoped. The application refuses to start without a configured SQL Server connection.

## Endpoints

- Swagger UI: `/swagger`
- Liveness: `/health/live` (does not query SQL Server)
- Readiness: `/health/ready` (checks the configured SQL Server context)

The API requires a signed Bearer token for application endpoints. In Development, it generates a temporary in-memory signing key if `Authentication:SigningKey` is not configured. Configure a stable secret outside Development through user secrets or `Authentication__SigningKey`; use at least 32 UTF-8 bytes. The mock token and authorization probe routes are Development-only and are for testing authentication/authorization, not application sign-in.

Example test flow after starting the API:

```powershell
$tokenResponse = Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/testing/mock-token `
  -ContentType "application/json" -Body '{"role":"handler"}'
$headers = @{ Authorization = "Bearer $($tokenResponse.accessToken)" }
Invoke-RestMethod -Uri http://localhost:5000/api/testing/identity -Headers $headers
Invoke-RestMethod -Uri http://localhost:5000/api/testing/roles/manager -Headers $headers
```

The identity probe should return the signed-in test user, role, and organisation. The handler's manager probe should return HTTP 403. Use `supervisor` or `manager` in the token request to check higher role policies. The sample uses the repository's HTTP launch profile on port `5214`.

## Tests

Run the backend test suite from `backend/`:

```powershell
dotnet test ClaimsModule.sln
```

Domain policy tests are database-independent. Persistence append-only guard tests use EF Core InMemory; they do not replace SQL Server integration tests.

## Seed data

The initial EF Core migration seeds the assessment's five simulated policies, their coverage types, ten active cause-of-loss codes, allowed claim status transitions, and the 2026 claim-number counter for the fixed assessment organisation.
