# Task Log

## 2026-12-06 — Backend folder relocation

- Moved the .NET solution, source projects, SDK/tool configuration, shared build properties, and backend README under `backend/`.
- Updated backend setup instructions and memory-bank references for the new paths; the root-level requirements, memory bank, secrets, and repository instructions remain at the repository root.
- `dotnet build ClaimsModule.sln --no-restore` from `backend/` succeeded with 0 warnings and 0 errors. No tests were run for this path-only relocation.

## 2026-12-06 — T01 persistence model and migration

- Added `ReservePostingProjection` so Hangfire can record current posting state without updating immutable `ReserveHistory`.
- Added organisation filtering for claim-number counters and dashboard indexes for assigned handler and loss date.
- Generated `AddReservePostingProjectionAndClaimQueryIndexes`; the idempotent migration SQL script was generated and inspected, then the temporary script was removed.
- Build and migration generation succeeded. No tests were run because the test foundation is T02; the migration was not applied because no database is configured.

## 2026-12-06 — Local SQL configuration and migrations

- Added a gitignored `backend/local.settings.json` and configuration loading shared by API startup and EF design-time commands; generated its SQL connection string from the provided local server/database entries using Windows integrated authentication.
- Restored and built the solution successfully, applied both migrations, confirmed no migrations remain pending, and verified `/health/ready` returns HTTP 200 `Healthy`.
- Verified migration seed counts: 5 policies, 10 cause codes, 12 status transitions, and one claim-number counter.
- No tests were run because the test foundation is T02. No secret values were copied to tracked files or output.

## 2026-12-06 — T02 test foundation and domain rule coverage

- Added `backend/tests/ClaimsModule.Tests` with xUnit v3 and EF Core InMemory; registered it in the solution.
- Added reusable domain policies and tests for seeded claim transitions, FNOL issues, opening/closure, claimant removal, reserve authority, self-approval, aggregate overrides, and immutable ledgers.
- `dotnet test ClaimsModule.sln --no-restore` passed 28 tests; `dotnet build ClaimsModule.sln --no-restore` succeeded with 0 warnings and 0 errors.
- Tests are database-independent; API handler and SQL integration coverage remains for later tasks.

## 2026-12-03 — Assessment requirements traceability

- Read repository instructions and both assessment DOCX sources.
- Business Analyst extracted requirements into traceable IDs and identified six unresolved interpretations.
- Project owner approved the six proposed resolutions.
- Populated `REQUIREMENTS.md`, `BUSINESS-RULES.md`, `DECISIONS.md`, `ACCEPTANCE-CRITERIA.md`, and `CURRENT-STATUS.md`.
- Recorded that implementation status was not assessed and no tests were run for this documentation-only task in `TEST-RESULTS.md`.

## 2026-12-03 — Solution architecture design

- Invoked the Solution Architect agent to review project boundaries, aggregates, CQRS, transaction boundaries, EF Core, validation, authorization, error responses, audit, job idempotency, and document storage.
- Architect confirmed no application source/solution exists to review, so recommendations describe a target architecture.
- Updated `ARCHITECTURE.md`; added supporting `DATABASE-DESIGN.md` and `API-DESIGN.md`.
- Recorded the soft-delete versus immutable-history conflict as pending owner confirmation; outbox remains a recommendation rather than an accepted requirement.
- No application code changed and no tests/builds were run.

## 2026-12-03 — .NET 9 backend foundation

- Backend Engineer created the five-project .NET 9 solution and initial persistence/API foundation.
- Owner confirmed DEC-07; audit and reserve history have no soft-delete columns and EF rejects modifications/deletes.
- Pinned SDK selection to .NET 9 using `global.json`; package and local EF tool versions support net9.
- Added SQL Server configuration, EF Core mappings/migration and simulated reference/policy seed data, MediatR/FluentValidation registration, structured JSON console logging, Problem Details exception handling, and health endpoints.
- AutoMapper pinned to patched 15.1.4; license key is configuration-only and must be provided outside source control.
- Added the organisation-scoped cause-code alternate key and LossEvent FK after review.
- Build, migration script generation, and package vulnerability audit succeeded on SDK 9.0.200. No tests run; migration not applied because no SQL Server connection was configured. Details in `TEST-RESULTS.md`.
