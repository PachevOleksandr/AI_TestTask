# Claims Management System

Backend foundation for the assessment-defined Claims Management System. The current backend scaffold provides the Clean Architecture solution, SQL Server persistence model, seeded reference data, MediatR validation pipeline, API error handling, JSON console logs, Swagger, and health endpoints. Claim workflow handlers and frontend features are separate implementation work.

## Prerequisites

- .NET 9 SDK
- SQL Server 2022 or Azure SQL

Run backend commands from `backend/`. If your shell starts at the repository root, use `Set-Location backend` first.

## Configure SQL Server

Do not commit connection strings or credentials. Copy `local.settings.json.example` to `local.settings.json` in this directory, then fill in its settings. The real file is gitignored and is loaded by both API startup and EF migration tooling. It contains the API listen URL, SQL connection, authentication signing key, AutoMapper license key, and document storage configuration. Environment variables override values from the local settings file.

For a development API run without the local settings file, set the secret with:

```powershell
dotnet user-secrets set "ConnectionStrings:ClaimsDatabase" "<your SQL Server connection string>" --project src/ClaimsModule.API
```

The example lists all supported backend settings. AutoMapper 15.1.4 requires a valid license key. Outside Development, configure `Authentication:SigningKey` with at least 32 bytes of cryptographically random material. Never commit either value.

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
$apiUrl = (Get-Content -Raw local.settings.json | ConvertFrom-Json).Api.Urls.TrimEnd('/')
$tokenResponse = Invoke-RestMethod -Method Post -Uri "$apiUrl/api/testing/mock-token" `
  -ContentType "application/json" -Body '{"role":"handler"}'
$headers = @{ Authorization = "Bearer $($tokenResponse.accessToken)" }
Invoke-RestMethod -Uri "$apiUrl/api/testing/identity" -Headers $headers
Invoke-RestMethod -Uri "$apiUrl/api/testing/roles/manager" -Headers $headers
```

Read `Api:Urls` from the local settings file when making requests; it controls the API listener. The identity probe should return the signed-in test user, role, and organisation. The handler's manager probe should return HTTP 403. Use `supervisor` or `manager` in the token request to check higher role policies. For the REST Client `.http` file, set process environment variable `API_HOST` to the same configured URL.

## Frontend development

Copy `frontend/local.settings.json.example` to `frontend/local.settings.json` and set `Api:Endpoint` to the backend origin configured in `backend/local.settings.json`. Then run `npm start` from `frontend/`; its development proxy forwards `/api` and `/health` to that endpoint. The frontend settings file is gitignored and must contain no secrets because it is used only for the local development proxy.

## Tests

Run the backend test suite from `backend/`:

```powershell
dotnet test ClaimsModule.sln
```

Domain policy tests are database-independent. Persistence append-only guard tests use EF Core InMemory; they do not replace SQL Server integration tests.

## Seed data

The initial EF Core migration seeds the assessment's five simulated policies, their coverage types, ten active cause-of-loss codes, allowed claim status transitions, and the 2026 claim-number counter for the fixed assessment organisation.
