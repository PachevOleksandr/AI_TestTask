# Target Architecture Requirements

## Status

This document records the assessment-required architecture and accepted structural decisions. It is a target design reference, not confirmation that the application currently implements these choices. See `CURRENT-STATUS.md` for the scope of review performed.

## Required technology

- .NET 9 / C# 13 and ASP.NET Core Web API.
- Clean Architecture with Domain, Application, Infrastructure, Persistence, and API projects/layers.
- MediatR 12+ for CQRS; every state change is a command and every read is a query.
- EF Core 9 with SQL Server 2022 or Azure SQL, FluentValidation, AutoMapper, and Unit of Work.
- Hangfire for GL posting and SLA monitoring jobs.
- Angular 18+, Angular Material or equivalent, and reactive forms.
- Azure Blob Storage as primary document storage with local filesystem fallback.

## Layer boundaries

- **Domain:** entities, value objects, domain events, and enumerations; business invariants belong here or in the Application domain workflow, not controllers or UI components.
- **Application:** MediatR commands/queries and handlers, validators, DTOs, service interfaces, and AutoMapper profiles.
- **Infrastructure:** external integrations and Hangfire job definitions; implement `IStorageService` with Azure Blob and local filesystem providers.
- **Persistence:** EF Core DbContext, Fluent entity configurations, repositories, migrations, and Unit of Work.
- **API:** ASP.NET Core controllers, middleware, authentication simulation/configuration, and startup wiring. Controllers translate HTTP to application requests and do not contain business rules.
- **Frontend:** feature routes and components call APIs through typed services; state and validation rules remain in the service/application boundary as appropriate.

## Request and event flow

1. API receives an authenticated request and dispatches a MediatR command or query.
2. FluentValidation runs for commands through the application pipeline.
3. Command handlers apply business rules through domain/application abstractions and coordinate persistence with Unit of Work.
4. Domain events represent significant state changes. Audit writes are performed through `IAuditLogService` and are append-only.
5. Approved reserve transactions enqueue the GL posting job. The recurring SLA job records breach events without changing claim state.

## Persistence and data conventions

- Use EF Core migrations; schema creation does not run as raw SQL at application startup.
- Use sequential GUID primary keys, `DECIMAL(19,4)` monetary values, UTC `DATETIMEOFFSET(7)` timestamps, soft-delete fields, audit columns, organisation/tenant IDs, and rowversion concurrency on aggregate roots.
- Configure entities with Fluent API and global soft-delete filters. Seed reference and simulated policy data through `HasData` or migration-time inserts.
- Claim creation, child records, initial reserve and transactional claim-number allocation commit atomically.
- Reserve history is append-only; do not overwrite reserve transactions to represent adjustments.

## Background processing

- `PostGLReserveChangeJob` is queued only after a reserve is approved. Use `Reserve:{ReserveId}:Change:{ChangeSequence}` as the idempotency key and make retries safe.
- `SlaMonitoringJob` runs every 15 minutes, looks for Draft/Open claims stale for 48 hours, and deduplicates events for 24 hours.
- Job behavior and audit events are specified in `REQUIREMENTS.md` and `BUSINESS-RULES.md`.

## Storage and deployment

- Azure Blob Storage is the production provider; generate a one-hour SAS URL for downloads without proxying Azure bytes through the API.
- Local filesystem storage is the fallback. Local downloads use an authenticated application handler; the uploads directory is not public static content. See DEC-06.
- Assessment expects public frontend/backend deployment on Azure and a basic build/migration/deploy CI/CD pipeline. Environment configuration and credentials must not be committed.

## Related decisions and specifications

- `DECISIONS.md` records accepted interpretations for claim numbering, warning acknowledgement, reserve override, negative recovery transactions, transition roles, and local downloads.
- `REQUIREMENTS.md` provides traceable functional, API, frontend, job, document, audit, data, and delivery requirements.
- `ACCEPTANCE-CRITERIA.md` provides derived verification scenarios.
