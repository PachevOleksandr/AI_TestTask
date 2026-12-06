# Current Status

## As of 2026-12-06

### Completed work

- Extracted assessment requirements into traceable IDs covering functional scope, roles/permissions, lifecycle, FNOL validation, reserve authority, API, frontend, background jobs, documents, audit, architecture/data conventions, and delivery requirements.
- Recorded derived acceptance scenarios linked to requirement IDs.
- Recorded the eight owner-approved interpretations in `DECISIONS.md` and reflected relevant rules in `BUSINESS-RULES.md`.
- Had the Solution Architect review the requested architecture areas and documented the target design in `ARCHITECTURE.md`, with supporting logical schema and HTTP contract in `DATABASE-DESIGN.md` and `API-DESIGN.md`.
- Added the .NET 9 backend solution foundation: five projects, DI, SQL Server/EF Core configuration, MediatR validation pipeline, API exception handling, JSON console logging, health checks, initial migration, and seeded policy/reference data.
- Added the .NET 9 xUnit test project and domain rule policies for lifecycle transitions, FNOL validation, opening/closure, claimant removal, reserve authority/approval, and aggregate overrides. Append-only persistence guards have database-independent tests.

### Implementation status

Backend foundation and T01 persistence work are implemented. Full claims workflow handlers, authorization, Hangfire jobs, and Angular features remain pending. The local database is configured through the gitignored `backend/local.settings.json`; all current migrations have been applied and the API database readiness endpoint returned Healthy. See `TEST-RESULTS.md` for observed build/package/migration checks.

The backend now lives under `backend/`. T01 persistence work is complete: current reserve posting state is stored in a separate `ReservePostingProjection`, claim-number counter queries are organisation-filtered, claim handler/loss-date query indexes are mapped, and a follow-up EF migration has been generated and applied to the configured local database. T02 test foundation and domain rule coverage are complete; workflow handlers, API integration tests, and SQL integration tests remain pending.

### Pending implementation choices

- Owner accepted DEC-07: append-only `ClaimAuditLog` and immutable `ReserveHistory` are excluded from soft-delete updates; the initial EF model follows this.
- Transactional Hangfire outbox is recommended to close the approval/enqueue failure gap, but is not mandated by the assessment; evaluate when background jobs are implemented.
- AutoMapper 15.1.4 uses the local license key in gitignored settings; no key is committed.
- GL posting must update `ReservePostingProjection`; Hangfire must not update immutable ReserveHistory posting fields.

### Current source-of-truth files

- Assessment source: `docs/requirements/`.
- Requirement catalog: `memory-bank/REQUIREMENTS.md`.
- Business rules: `memory-bank/BUSINESS-RULES.md`.
- Accepted decisions: `memory-bank/DECISIONS.md`.
- Acceptance scenarios: `memory-bank/ACCEPTANCE-CRITERIA.md`.
- Verification evidence: `memory-bank/TEST-RESULTS.md`.

### Next implementation work

Continue with assessment workflow handlers and jobs using the architecture and traceability docs above. Resolve any newly discovered ambiguity before implementing behavior affecting architecture, financial controls, security, or workflow.
